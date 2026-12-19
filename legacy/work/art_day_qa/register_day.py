from pathlib import Path
p=Path('art_day/scene.js')
s=p.read_text(encoding='utf-8')
start=s.index('// The wet edge')
s=s[:start]+s[s.index('const boundary=',start):]
maps={
'const boundary=':'[[213,213],[462,214],[810,211],[1133,214],[1373,214],[1600,215],[1600,450],[521,450],[542,437],[566,426],[585,418],[599,413],[604,407],[587,399],[573,395],[564,378],[555,366],[523,354],[491,346],[445,335],[395,324],[333,315],[279,305],[228,293],[205,286],[199,273]]',
'const shoreMap=':'{rabbitPath:[[222,345],[265,350],[307,369],[350,378],[389,382],[431,400],[470,417]],branchPath:[[207,108],[230,89],[264,70],[297,57],[325,53],[350,54],[377,58],[405,59],[430,55]],beds:[[204,365,48,14],[348,394,55,17],[433,419,37,14],[150,406,34,14]]}',
'const villageMap=':'{window:[1384,141,44,30],door:[1475,143,22,30],path:[[1253,177],[1307,179],[1379,177],[1433,180],[1493,181]],scale:.81,yard:[1248,159,254,29],pots:[[1466,177],[1475,177]],pile:[1330,185]}',
'const railMap=':'{path:[[0,182],[460,180.5],[805,180],[1184,179.7],[1600,179]],scale:1.62,gap:23,firstFrontFraction:.625,reflection:{axis:212,opacity:.28,vertical:.87,clip:waterPath},crossing:{x:1185,y:177,lights:[[1176,136],[1192,136]]},occluders:[polygon([[0,0],[260,0],[232,39],[211,71],[194,108],[183,144],[170,177],[158,205],[0,218]]),polygon([[1296,134],[1325,120],[1324,89],[1309,84],[1349,60],[1474,47],[1510,79],[1500,82],[1508,115],[1543,140],[1536,181],[1306,182]]),polygon([[1519,0],[1529,0],[1529,198],[1519,198]]),polygon([[1181,103],[1188,103],[1188,184],[1181,184]])]}',
'const world=':"{water,waterPath,waterY:x=>212.8+1.5*Math.cos(x/190),shore:shoreMap,village:villageMap,rail:railMap,perches:[{x:136,y:275},{x:26,y:275},{x:402,y:49}],reeds:[[493,359],[549,397],[1498,438],[1572,386]],sun:{x:815,y:95},paintCanopy:false,food:[],wind:.2,time:0,season:'spring',weather:'clear'}"
}
lines=s.splitlines()
for i,line in enumerate(lines):
    for key,value in maps.items():
        if line.startswith(key):lines[i]=key+value+';'
p.write_text(('\n'.join(lines)+'\n').replace("key='mizube-biyori-2'","key='mizube-biyori-daylight-1'"),encoding='utf-8')
