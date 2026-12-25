"""Score delivered data by the input video time at WebSocket reception."""
from pathlib import Path
import statistics as st
import json,sys,csv
refs=json.loads(Path('reference.json').read_text())
def score(file):
    name=file.name.removesuffix('-ws.json')
    r=refs[name]
    fps=r['fps']
    a,b=r['first']/fps,r['last']/fps
    peaks=[i/fps for i in r['peaks']]
    rows=json.loads(file.read_text())
    times=[row['video'] for row in rows]
    assert times==sorted(times)
    on,off=[],[]
    prev=False
    for x in rows:
        walking=x['state']=='walking' and x['speed']>0
        if walking!=prev:(on if walking else off).append(x['video'])
        prev=walking
    start=next(t for t in on if t>=a-.15)
    stop=next((t for t in off if t>b-.5),None)
    false=[t for t in on if t<a-.15]
    drop=[t for t in off if start<t<b-.5]
    def avg(begin,end,key):
        total=0
        for x,y in zip(rows,rows[1:]):
            delta=min(end,y['video'])-max(begin,x['video'])
            if delta>0:total+=delta*x[key]
        return total/(end-begin)
    def steps(t):return ([x['steps'] for x in rows if x['video']<t] or [0])[-1]
    ref=60*(len(peaks)-1)/(peaks[-1]-peaks[0])
    # Single-step transient reported separately: use the interval from second to last peak.
    baseline=60*(len(peaks)-2)/(peaks[-1]-peaks[1])
    cad=avg(peaks[1],peaks[-1],'cadence')
    v=avg(peaks[1],peaks[-1],'speed')
    return dict(run=file.parent.name,clip=name,start_s=round(start,3),stop_s=round(stop,3) if stop else None, start_ms=round(1000*(start-a)),stop_ms=round(1000*(stop-b)) if stop else None,pre_starts=len(false),interruptions=len(drop),count=steps(b+.7)-steps(a-.15),reference=len(peaks),total=steps(100),overall_spm=round(ref,2),reference_spm=round(baseline,2),output_spm=round(cad,2),reference_mps=round(baseline*.7/60,3),output_mps=round(v,3),lost_frames=sum(x['state']=='lost' for x in rows),held_frames=sum(bool(x.get('held')) for x in rows))
if __name__=='__main__':
    out=None
    for folder in sys.argv[1:]:
        for clip in refs:
            f=Path(folder)/(clip+'-ws.json')
            if not f.exists(): continue
            item=score(f)
            if not out:
                out=csv.DictWriter(sys.stdout,fieldnames=list(item))
                out.writeheader()
            out.writerow(item)
