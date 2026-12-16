// Canonical units: km/h, kW, N·m, kg, kPa, °C, km and mm.
// Conversion is numeric only; formatting and rounding belong at the presentation boundary.
const HorizonUnits = (() => {
  const definitions = Object.freeze({
    speed:{'km/h':1,mph:1.609344},
    power:{kW:1,PS:.73549875,hp:.7456998715822702},
    torque:{Nm:1,'lb-ft':1.3558179483314004},
    mass:{kg:1,lb:.45359237},
    pressure:{kPa:1,bar:100,psi:6.894757293168},
    temperature:{C:1,F:1},
    distance:{km:1,mi:1.609344},
    length:{mm:1,cm:10,in:25.4}
  });
  for(const values of Object.values(definitions))Object.freeze(values);
  const presets=Object.freeze({
    metric:Object.freeze({speed:'km/h',power:'kW',torque:'Nm',mass:'kg',pressure:'bar',temperature:'C',distance:'km',length:'mm'}),
    imperial:Object.freeze({speed:'mph',power:'hp',torque:'lb-ft',mass:'lb',pressure:'psi',temperature:'F',distance:'mi',length:'in'})
  });
  function convert(value,quantity,from,to){
    const units=definitions[quantity];
    if(typeof value!=='number'||!Number.isFinite(value)||!units||!Object.hasOwn(units,from)||!Object.hasOwn(units,to))throw new TypeError('Invalid unit conversion');
    if(quantity==='temperature'){const c=from==='F'?(value-32)*5/9:value;return to==='F'?c*9/5+32:c}
    return value*units[from]/units[to];
  }
  return Object.freeze({definitions,presets,convert});
})();
if(typeof module!=='undefined'&&module.exports)module.exports=HorizonUnits;
