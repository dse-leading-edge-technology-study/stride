import json,sys,numpy as np
for name in sys.argv[1:]:
 data=json.load(open('results/poses/'+name+'.json'))
 print(name,len(data),sum(bool(p) for t,p,_ in data))
 for i,(t,p,ms) in enumerate(data):
    if not p or i%3 or (i>80 and not 142<i<169):continue
    l=p[0]; y=lambda j:l[j]['y']
    L=(y(27)+y(28)-y(23)-y(24))/2
    print('%4.2f'%t,*[round((y(j+1)-y(j))/L*100) for j in [25,27,29,31]],int(min(l[j]['visibility'] for j in [25,26,27,28])*100))
