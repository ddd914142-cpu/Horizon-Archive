// Preserve the established command while exercising the actual WebUI in headless Edge.
const {spawnSync}=require('node:child_process');
const path=require('node:path');
const result=spawnSync('python',[path.join(__dirname,'theme-preview-browser.py')],{stdio:'inherit'});
if(result.error){console.error(result.error);process.exit(1)}
process.exit(result.status ?? 1);
