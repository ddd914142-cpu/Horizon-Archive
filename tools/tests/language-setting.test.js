// Preserve the established test command while exercising the actual WebUI in headless Edge.
const {spawnSync}=require('node:child_process');
const path=require('node:path');
const test=path.join(__dirname,'language-setting-browser.py');
const result=spawnSync('python',[test],{stdio:'inherit'});
if(result.error){console.error(result.error);process.exit(1)}
process.exit(result.status ?? 1);
