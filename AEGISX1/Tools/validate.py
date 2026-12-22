#!/usr/bin/env python3
"""Static checks + arithmetic projection of the AEGIS-X1 config. NOT a KSP test."""
import re, os, sys
root = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..')
cfg = open(os.path.join(root,'GameData/AEGISX1/Parts/AEGIS-X1/AEGIS-X1.cfg')).read()
cs  = open(os.path.join(root,'Source/AEGISModeController.cs')).read()
G=9.80665; DENS={'LiquidFuel':0.005,'XenonGas':0.0001,'ElectricCharge':0.0}

def parse(text):
    text=re.sub(r'//.*','',text); lines=[l.strip() for l in text.splitlines() if l.strip()]
    pos=0
    def node():
        nonlocal pos
        n={'kv':{},'kids':[]}
        while pos<len(lines):
            l=lines[pos]
            if l=='}': pos+=1; return n
            if '=' in l:
                k,v=[s.strip() for s in l.split('=',1)]; n['kv'].setdefault(k,[]).append(v); pos+=1
            else:
                name=l; pos+=1; assert lines[pos]=='{'; pos+=1
                c=node(); c['name']=name; n['kids'].append(c)
        return n
    return node()
part=parse(cfg)['kids'][0]
assert part['name']=='PART'
mods=[k for k in part['kids'] if k['name']=='MODULE']
engines={m['kv']['engineID'][0]:m for m in mods if m['kv']['name'][0]=='ModuleEnginesFX'}
ctrl=[m for m in mods if m['kv']['name'][0]=='AEGISModeController'][0]
assert set(engines)=={'NervMode','HybridMode','DawnMode'}
for k,d in (('nervEngineID','NervMode'),('hybridEngineID','HybridMode'),('dawnEngineID','DawnMode')):
    assert ctrl['kv'][k][0]==d and re.search(r'public string '+k+r' = "'+d+'"',cs)
assert len(engines)==3 and not any(m['kv']['name'][0]=='MultiModeEngine' for m in mods)
# effects referenced must exist
eff={k['name'] for k in part['kids'] if k['name']=='EFFECTS' for k in k['kids']}
for e in engines.values():
    for f in ('runningEffectName','engageEffectName','disengageEffectName','flameoutEffectName','powerEffectName'):
        for v in e['kv'].get(f,[]): assert v in eff,(f,v)
assert engines['DawnMode']['kv']['powerEffectName']==['IonPlume']
assert 'IonPlume' in eff
assert all(e['kv']['thrustVectorTransformName'][0]=='thrustTransform' for e in engines.values())
# C# sanity
for a,b in ('{}','()','[]'): assert cs.count(a)==cs.count(b),(a,b)
print('structure OK: 3 engines, controller IDs match, effects defined, no MultiModeEngine\n')

def curve(e):
    c=[c for c in e['kids'] if c['name']=='atmosphereCurve'][0]['kv']['key']
    return {float(k.split()[0]):float(k.split()[1]) for k in c}
spec={'NervMode':dict(vac=60,asl=13.875,isp=(800,185),res={'LiquidFuel':1.53}),
      'HybridMode':dict(vac=30,asl=6.9615,isp=(1190.1,276.2),res={'LiquidFuel':0.504,'XenonGas':0.504,'ElectricCharge':10.0}),
      'DawnMode':dict(vac=2,asl=0.048,isp=(4200,100),res={'XenonGas':0.486,'ElectricCharge':8.74})}
ok=True
for name,e in engines.items():
    F=float(e['kv']['maxThrust'][0]); cv=curve(e); ispv,ispa=cv[0],cv[1]
    props=[(p['kv']['name'][0],float(p['kv']['ratio'][0])) for p in e['kids'] if p['name']=='PROPELLANT']
    mix=sum(r*DENS[n] for n,r in props); mdot=F/(ispv*G)
    flow={n:r*mdot/mix for n,r in props}
    asl=F*ispa/ispv; s=spec[name]
    pm=sum(flow[n]*DENS[n] for n in flow)  # propellant mass flow, EC counts 0
    print(f'{name}: Fvac {F} kN (spec {s["vac"]}) | Fasl {asl:.4f} kN (spec {s["asl"]}) | Isp {ispv}/{ispa} (spec {s["isp"]})')
    print(f'   prop mass flow {pm*1000:.4f} kg/s -> Isp check {F/(pm*G):.2f}')
    for n in flow:
        print(f'   {n}: {flow[n]:.4f} units/s  (spec {s["res"][n]})  10 s: {flow[n]*10:.3f}   50% throttle: {flow[n]*.5:.4f}')
    assert abs(F-s['vac'])<1e-9 and abs(asl-s['asl'])<(1e-3 if name=='DawnMode' else 2e-4)
    for n in s['res']:
        assert n in flow and abs(flow[n]-s['res'][n])/s['res'][n]<0.005,(name,n,flow[n])
    assert set(flow)==set(s['res'])-({'ElectricCharge'} if name=='NervMode' else set())
print('\nNerv EC generation (controller): +5.0/s -> 10 s: +50.0, 50% throttle: +2.5/s')
print('All arithmetic checks passed (projection from KSP\'s flow formula, not measured in-game).')
