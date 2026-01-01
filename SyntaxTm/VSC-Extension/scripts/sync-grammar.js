const fs = require('fs');
const path = require('path');

const externalSrc = path.resolve(__dirname, '..', '..', 'lvmi.tmLanguage.json');
const internalDst = path.resolve(__dirname, '..', 'lvmi.tmLanguage.json');

try {
  fs.copyFileSync(externalSrc, internalDst);
  console.log(`Synced grammar from ${externalSrc} -> ${internalDst}`);
} catch (err) {
  console.warn(`Warning: could not sync grammar (${err.message}). Ensure lvmi.tmLanguage.json exists at ${externalSrc}.`);
}
