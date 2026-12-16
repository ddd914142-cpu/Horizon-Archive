const assert=require('node:assert/strict'),u=require('../../WebUI/js/units.js');
const near=(actual,expected)=>assert.ok(Math.abs(actual-expected)<1e-9,`${actual} != ${expected}`);
near(u.convert(1,'speed','mph','km/h'),1.609344);near(u.convert(1,'power','hp','kW'),.7456998715822702);near(u.convert(1,'power','PS','kW'),.73549875);
near(u.convert(1,'torque','lb-ft','Nm'),1.3558179483314004);near(u.convert(1,'mass','lb','kg'),.45359237);near(u.convert(1,'pressure','psi','kPa'),6.894757293168);
near(u.convert(32,'temperature','F','C'),0);near(u.convert(-40,'temperature','C','F'),-40);near(u.convert(100,'temperature','C','F'),212);
near(u.convert(1,'distance','mi','km'),1.609344);near(u.convert(1,'length','in','mm'),25.4);near(u.convert(10,'length','cm','mm'),100);
for(const [quantity,units] of Object.entries(u.definitions))for(const from of Object.keys(units))for(const to of Object.keys(units))near(u.convert(u.convert(123.456,quantity,from,to),quantity,to,from),123.456);
for(const invalid of [()=>u.convert(NaN,'length','mm','in'),()=>u.convert(1,'length','mm','psi'),()=>u.convert(1,'fake','mm','in')])assert.throws(invalid,TypeError);
console.log('Eight unit families, presets, affine temperatures, roundtrips and validation: passed.');
