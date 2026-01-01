const path = require('path');
const fs = require('fs');
const vscode = require('vscode');
const { LanguageClient, TransportKind } = require('vscode-languageclient/node');

let client;

function resolveServerPath(context) {
  const exe = process.platform === 'win32' ? 'lsp_server.exe' : 'lsp_server';
  const workspaceFolders = vscode.workspace.workspaceFolders;
  const base = workspaceFolders && workspaceFolders.length > 0
    ? workspaceFolders[0].uri.fsPath
    : path.join(context.extensionPath, '..');
  return path.join(base, 'Binary', exe);
}

function activate(context) {
  const serverPath = resolveServerPath(context);
  if (!fs.existsSync(serverPath)) {
    vscode.window.showErrorMessage(`C-Hyphen LSP server not found at ${serverPath}. Build Binary/lsp_server first.`);
    return;
  }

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
}

function deactivate() {
  return client ? client.stop() : undefined;
}

module.exports = { activate, deactivate };
