"""Check state transitions and stable speed using the time at socket reception."""
import json,statistics as stats
from pathlib import Path
all_delays=[[],[]]
for name in ['demo','front','oblique','slow','control','burst']:
 rows=json.loads(Path('results/'+name+'-ws.json').read_text())
 ideal={'slow':[1,7],'control':[],'burst':[1,2,2.45,3.45,4,8,8.5,10.5]}.get(name,[1,5,6.5,10.5])
 intervals={'slow':[(2,7,80)],'control':[],'burst':[]}.get(name,[(2,5,120),(7.5,10.5,150)])
 prev=False
 events=[]
 for r in rows:
    walking=r['state']=='walking'
    assert walking==(r['speed']>0)
    if walking!=prev:events.append(r['video'])
    prev=walking
 assert len(ideal)==len(events),(name,events)
 delays=[round((a-b)*1000) for a,b in zip(events,ideal)]
 assert all(0<=v<450 for v in delays),(name,delays)
 for i in [0,1]:all_delays[i]+=delays[i::2]
 print(name,'start (ms)',delays[::2],'stop (ms)',delays[1::2])
 for start,end,rate in intervals:
    speeds=[r['speed'] for r in rows if start<=r['video']<end]
    mae=stats.mean(abs(v-.7*rate/60) for v in speeds)
    print(' ',rate,'steps/min, mean %.3f m/s, MAE %.3f m/s'%(stats.mean(speeds),mae))
    assert mae<.16
for kind,values in zip(['start','stop'],all_delays):
 print(kind,len(values),min(values),stats.median(values),max(values))
