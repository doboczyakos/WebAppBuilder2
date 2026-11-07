const fs = require('node:fs');
const path = require('node:path');
const ts = require('typescript');
const root = path.resolve(__dirname, '..');
let files = 0;
const diagnostics = [];

function visit(folder) {
  for (const entry of fs.readdirSync(folder, { withFileTypes: true })) {
    const name = path.join(folder, entry.name);
    if (entry.isDirectory()) visit(name);
    else if (name.endsWith('.ts')) {
      files++;
      const source = ts.createSourceFile(name, fs.readFileSync(name, 'utf8'), ts.ScriptTarget.Latest, true);
      diagnostics.push(...source.parseDiagnostics);
    }
  }
}

visit(path.join(root, 'src'));

if (diagnostics.length) {
  console.error(ts.formatDiagnosticsWithColorAndContext(diagnostics, {
    getCurrentDirectory: () => root, getCanonicalFileName: name => name, getNewLine: () => '\n'
  }));
  process.exitCode = 1;
} else console.log(`PASS: ${files} frontend TypeScript files parsed. No Angular/Blockly semantic type-check was performed.`);
