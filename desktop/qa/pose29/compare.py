"""Compare matched pose runs from check.py, without quantising the animation clock."""
import csv, sys, statistics
from pathlib import Path
base=Path(__file__).parent
for label in sys.argv[1:]:
    assert label.isalnum()
    rows = [{k:float(v) for k,v in row.items()} for row in csv.DictReader((base/(label+'.csv')).open())]
    print(label,len(rows),'intervals',sum(not r['sad'] for r in rows),'equal')
    phase=[r for r in rows if r['fore']>0 or r['rear']>0]
    print('fore or rear lifted',len(phase),'samples',phase[0]['t'],phase[-1]['t'])
    held=[r for r in rows if min(r['fore'],r['rear'])>.999 and r['shake']==0]
    for c in ('d1460','d1480','d1500'):
        print(c,int(statistics.median(r[c] for r in held)),end=' ')
    print()
    ratio=[]
    limit=max(r['sad'] for r in rows)*.015
    for i in range(3,len(rows)-3):
        x=rows[i]['sad']
        if x<limit:continue
        ref=statistics.median(r['sad'] for r in rows[i-3:i]+rows[i+1:i+4])
        ratio.append((x/max(1,ref),rows[i]['t']))
    print('Max local SAD ratio vs 6 neighbours over 1.5%% gate: %.3f at %.4f'%max(ratio))
    for t in (386.40,398.991666667):
        v=[q for q in ratio if abs(q[1]-t)<.00002]
        if v:print('Fixed t',t,'ratio %.3f'%v[0][0])
