const path = require('path');
const fs = require('fs');
const vscode = require('vscode');
const { LanguageClient, TransportKind } = require('vscode-languageclient/node');

let client;
let serverMissingNotified = false;
let runnerMissingNotified = false;
let lastLvmiUri = null;
let isRunning = false;
let currentExecution = null;

async function setRunning(flag) {
  if (isRunning === flag) return;
  isRunning = flag;
  await vscode.commands.executeCommand('setContext', 'cHyphen.running', flag);
}

function createLogger() {
  const channel = null;
  return {
    info: (_msg) => {},
    error: (_msg) => {},
    channel
  };
}

function resolveServerPath(context, log) {
  const exe = process.platform === 'win32' ? 'lsp_server.exe' : 'lsp_server';
  const configured = vscode.workspace.getConfiguration('cHyphen').get('serverPath');
  const candidates = [];

  if (configured) candidates.push(configured);

  const workspaceFolders = vscode.workspace.workspaceFolders || [];
  for (const wf of workspaceFolders) {
    candidates.push(path.join(wf.uri.fsPath, 'Binary', exe));
  }

  const activeDoc = vscode.window.activeTextEditor?.document?.uri?.fsPath;
  if (activeDoc) {
    let dir = path.dirname(activeDoc);
    for (let i = 0; i < 5; i++) {
      candidates.push(path.join(dir, 'Binary', exe));
      const parent = path.dirname(dir);
      if (parent === dir) break;
      dir = parent;
    }
  }

  candidates.push(path.join(context.extensionPath, '..', 'Binary', exe));

  const seen = new Set();
  for (const c of candidates) {
    if (seen.has(c)) continue;
    seen.add(c);
    try {
      fs.accessSync(c, fs.constants.X_OK);
      return c;
    } catch (_) {
      continue;
    }
  }

  log.error(`Could not find lsp_server. Tried:\n${[...seen].join('\n')}`);
  return null;
}

function startClient(context, log) {
  if (client) return client;
  const serverPath = resolveServerPath(context, log);
  if (!serverPath) {
    if (!serverMissingNotified) {
      vscode.window.showErrorMessage(`C-Hyphen: lsp_server not found. Build Binary/lsp_server or set cHyphen.serverPath.`);
      serverMissingNotified = true;
    }
    return null;
  }

  log.info(`Starting server at ${serverPath}`);
  const serverDir = path.dirname(serverPath);
  const serverOptions = {
    run: { command: serverPath, options: { cwd: serverDir }, transport: TransportKind.stdio },
    debug: { command: serverPath, options: { cwd: serverDir }, transport: TransportKind.stdio }
  };

  const clientOptions = {
    documentSelector: [
      { scheme: 'file', language: 'c-hyphen' },
      { scheme: 'untitled', language: 'c-hyphen' }
    ],
    synchronize: {
      fileEvents: vscode.workspace.createFileSystemWatcher('**/*.lvmi')
    }
  };

  client = new LanguageClient('cHyphenLsp', 'C-Hyphen Language Server', serverOptions, clientOptions);
  context.subscriptions.push(client.start());
  return client;
}

function isLvmiDocument(doc) {
  if (!doc) return false;
  if (doc.languageId === 'c-hyphen') return true;
  return doc.fileName?.toLowerCase().endsWith('.lvmi');
}

function findInPath(names) {
  const envPath = process.env.PATH || '';
  const dirs = envPath.split(path.delimiter).filter(Boolean);
  for (const dir of dirs) {
    for (const name of names) {
      const full = path.join(dir, name);
      try {
        fs.accessSync(full, fs.constants.X_OK);
        return full;
      } catch (_) {
        continue;
      }
    }
  }
  return null;
}

function resolveRunnerPath(context, log) {
  const configured = vscode.workspace.getConfiguration('cHyphen').get('runPath');
  const candidates = [];
  const exeNames = process.platform === 'win32'
    ? ['c-hyphen.exe', 'C Hyphen.exe']
    : ['C Hyphen', 'c-hyphen'];

  if (configured) {
    if (path.isAbsolute(configured)) {
      candidates.push(configured);
    } else {
      const workspaceFolders = vscode.workspace.workspaceFolders || [];
      for (const wf of workspaceFolders) {
        candidates.push(path.join(wf.uri.fsPath, configured));
      }
      candidates.push(path.join(context.extensionPath, configured));
    }
  }

  const workspaceFolders = vscode.workspace.workspaceFolders || [];
  for (const wf of workspaceFolders) {
    for (const exe of exeNames) {
      candidates.push(path.join(wf.uri.fsPath, 'bin', 'Debug', 'net9.0', exe));
      candidates.push(path.join(wf.uri.fsPath, 'bin', 'Release', 'net9.0', exe));
      candidates.push(path.join(wf.uri.fsPath, 'Binary', exe));
      candidates.push(path.join(wf.uri.fsPath, exe));
    }
  }

  for (const exe of exeNames) {
    candidates.push(path.join(context.extensionPath, '..', exe));
    candidates.push(path.join(context.extensionPath, '..', 'bin', 'Debug', 'net9.0', exe));
    candidates.push(path.join(context.extensionPath, '..', 'bin', 'Release', 'net9.0', exe));
  }

  const pathHit = findInPath(exeNames);
  if (pathHit) candidates.push(pathHit);

  const seen = new Set();
  for (const c of candidates) {
    if (!c || seen.has(c)) continue;
    seen.add(c);
    try {
      fs.accessSync(c, fs.constants.X_OK);
      return c;
    } catch (_) {
      continue;
    }
  }

  log.error(`Could not find C-Hyphen runner. Tried:\n${[...seen].join('\n')}`);
  return null;
}

function getRunChannel() {
  if (!getRunChannel.channel) {
    getRunChannel.channel = vscode.window.createOutputChannel('C-Hyphen Run');
  }
  return getRunChannel.channel;
}

async function runActiveFile(context, log) {
  let doc = vscode.window.activeTextEditor?.document;
  if (!isLvmiDocument(doc)) {
    const fallback = vscode.window.visibleTextEditors.find((e) => isLvmiDocument(e.document));
    if (fallback) doc = fallback.document;
  }
  if (!isLvmiDocument(doc) && lastLvmiUri) {
    try {
      doc = await vscode.workspace.openTextDocument(lastLvmiUri);
    } catch (_) {
      doc = null;
    }
  }
  if (!doc || !isLvmiDocument(doc)) {
    vscode.window.showInformationMessage('C-Hyphen: Open a .lvmi file to run.');
    return;
  }

  if (doc.isDirty) {
    await doc.save();
  }

  const runnerPath = resolveRunnerPath(context, log);
  if (!runnerPath) {
    if (!runnerMissingNotified) {
      vscode.window.showErrorMessage('C-Hyphen: runner not found. Build the CLI or set cHyphen.runPath.');
      runnerMissingNotified = true;
    }
    return;
  }

  const filePath = doc.uri.fsPath;
  const args = ['--run', 'run-f', '-fi', `"${filePath.replace(/"/g, '\\"')}"`].join(' ');
  const cmd = `"${runnerPath.replace(/"/g, '\\"')}" ${args}`;

  const folders = vscode.workspace.workspaceFolders;
  const targetFolder = folders && folders.length > 0 ? folders[0] : undefined;
  const exec = new vscode.ShellExecution(cmd, { cwd: path.dirname(runnerPath) });
  const task = new vscode.Task(
    { type: 'cHyphenRun' },
    targetFolder ?? vscode.TaskScope.Workspace,
    'C-Hyphen Run',
    'c-hyphen',
    exec
  );
  const execution = await vscode.tasks.executeTask(task);
  currentExecution = execution;
  setRunning(true);
}

function stopRun() {
  if (currentExecution) {
    currentExecution.terminate();
    setRunning(false);
    return;
  }
  vscode.window.showInformationMessage('C-Hyphen: no active run to stop.');
}

async function restartRun(context, log) {
  if (currentExecution) {
    currentExecution.terminate();
  }
  await runActiveFile(context, log);
}

function activate(context) {
  const log = createLogger();

  const maybeStart = (doc) => {
    if (!isLvmiDocument(doc)) return;
    lastLvmiUri = doc.uri;
    if (!client) startClient(context, log);
  };

  vscode.workspace.textDocuments.forEach(maybeStart);
  maybeStart(vscode.window.activeTextEditor?.document);

  context.subscriptions.push(
    vscode.workspace.onDidOpenTextDocument(maybeStart),
    vscode.window.onDidChangeActiveTextEditor((editor) => maybeStart(editor?.document)),
    vscode.commands.registerCommand('cHyphen.runFile', () => runActiveFile(context, log)),
    vscode.commands.registerCommand('cHyphen.stopRun', () => stopRun()),
    vscode.commands.registerCommand('cHyphen.restartRun', () => restartRun(context, log)),
    vscode.workspace.onDidOpenTextDocument((doc) => {
      if (isLvmiDocument(doc)) lastLvmiUri = doc.uri;
    })
  );

  context.subscriptions.push(
    vscode.tasks.onDidStartTaskProcess((e) => {
      if (e.execution === currentExecution) setRunning(true);
    }),
    vscode.tasks.onDidEndTaskProcess((e) => {
      if (e.execution === currentExecution) {
        currentExecution = null;
        setRunning(false);
      }
    }),
    vscode.tasks.onDidEndTask((e) => {
      if (e.execution === currentExecution) {
        currentExecution = null;
        setRunning(false);
      }
    })
  );
  setRunning(false);
}

function deactivate() {
  return client ? client.stop() : undefined;
}

module.exports = { activate, deactivate };
