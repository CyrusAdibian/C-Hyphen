const path = require('path');
const fs = require('fs');
const vscode = require('vscode');
const { LanguageClient, TransportKind } = require('vscode-languageclient/node');

let client;

function createLogger() {
  const channel = vscode.window.createOutputChannel('C-Hyphen Language Server');
  return {
    info: (msg) => channel.appendLine(`[info] ${msg}`),
    error: (msg) => channel.appendLine(`[error] ${msg}`),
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
    for (let i = 0; i < 5; i++) { // climb a few parents looking for Binary/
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

function activate(context) {
  const log = createLogger();
  const serverPath = resolveServerPath(context, log);
  if (!serverPath) {
    vscode.window.showErrorMessage(`C-Hyphen: lsp_server not found. Build Binary/lsp_server or set cHyphen.serverPath.`);
    return;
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
    },
    outputChannel: log.channel
  };

  client = new LanguageClient('cHyphenLsp', 'C-Hyphen Language Server', serverOptions, clientOptions);
  context.subscriptions.push(client.start());
}

function deactivate() {
  return client ? client.stop() : undefined;
}

module.exports = { activate, deactivate };
