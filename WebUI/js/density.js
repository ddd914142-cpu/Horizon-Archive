(() => {
  const valid=value=>['compact','standard','spacious'].includes(value);
  const apply=value=>{document.documentElement.dataset.density=valid(value)?value:'standard'};
  apply(window.HA_INITIAL.settings?.density);
  window.HorizonDensity=Object.freeze({apply,valid});
  const validText=value=>['small','standard','large'].includes(value);
  const applyText=value=>{document.documentElement.dataset.textSize=validText(value)?value:'standard'};
  applyText(window.HA_INITIAL.settings?.textSize);
  window.HorizonTextSize=Object.freeze({apply:applyText,valid:validText});
  const validCorners=value=>['small','standard','large'].includes(value);
  const applyCorners=value=>{document.documentElement.dataset.cornerStyle=validCorners(value)?value:'standard'};
  applyCorners(window.HA_INITIAL.settings?.cornerStyle);
  window.HorizonCorners=Object.freeze({apply:applyCorners,valid:validCorners});
  const applyAnimations=value=>document.documentElement.classList.toggle('no-interface-animations',!value);
  applyAnimations(window.HA_INITIAL.settings?.interfaceAnimations!==false);
  window.HorizonAnimations=Object.freeze({apply:applyAnimations});
})();
