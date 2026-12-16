let cars=window.HA_INITIAL.cars;
const $=id=>document.getElementById(id),stateKey='fh6-garage-v2';
function yearOf(car){if(Number.isInteger(car.year))return car.year;const m=String(car.name||'').match(/^(\d{4})\s+/);return m?Number(m[1]):0}
function modelOf(car){return car.model||String(car.name||'').replace(/^\d{4}\s+/,'')}
function normalizeCars(){cars=cars.map(car=>Object.assign({},car,{year:yearOf(car),model:modelOf(car)}))}
normalizeCars();
const initialOwned=cars.filter(car=>car.owned).map(car=>car.name);
function readOwned(){return window.HA_INITIAL.owned}
function saveOwned(){window.chrome.webview.postMessage({type:'owned',names:[...owned]})}
const profileKey='fh6-profile-instances-v1';
function readProfile(){return window.HA_INITIAL.profile}
function saveProfile(result){try{localStorage.setItem(profileKey,JSON.stringify({version:1,instances:result.instances,instanceCount:result.instanceCount,catalogMatches:result.catalogMatches,duplicateInstances:result.duplicateInstances,unmatchedInstances:result.unmatchedInstances}));return true}catch{return false}}
const savedProfile=readProfile();
const compareIds=new Set();
const initialViews=window.HA_INITIAL.settings||{},initialView=(fallback,last)=>initialViews.rememberViews&&['table','cards'].includes(last)?last:(fallback==='cards'?'cards':'table'),viewByTab={catalog:initialView(initialViews.catalogView,initialViews.lastCatalogView),garage:initialView(initialViews.garageView,initialViews.lastGarageView)};
window.horizonImageOptions={showLiveries:initialViews.showLiveries!==false,showUpgradeImages:initialViews.showUpgradeImages!==false};
window.horizonRememberViews=!!initialViews.rememberViews;window.horizonCurrentViews=()=>({...viewByTab});
const sortByTab=window.HorizonSortPrefs?.read()||{catalog:{key:'make',ascending:true},garage:{key:'make',ascending:true}};
let owned=new Set(readOwned()??initialOwned),sortKey=sortByTab.catalog.key,sortAsc=sortByTab.catalog.ascending,currentTab='catalog',currentView=viewByTab.catalog,profileInstances=savedProfile?.instances||[];
window.horizonCurrentSorts=()=>sortByTab;
const textCollator=new Intl.Collator('ru',{numeric:true});
const classOrder=['D','C','B','A','S1','S2','R','X'];
function compareClasses(a,b,ascending=true){const x=classOrder.indexOf(String(a??'').toUpperCase()),y=classOrder.indexOf(String(b??'').toUpperCase());if(x<0||y<0)return x<0&&y<0?String(a??'').localeCompare(String(b??'')):x<0?1:-1;return (x-y)*(ascending?1:-1)}
const distinct=key=>[...new Set(cars.map(car=>car[key]).filter(Boolean))].sort((a,b)=>textCollator.compare(String(a),String(b)));
