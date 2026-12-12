"""Summarize measurements in the two delivered MP4s using the same unobstructed segment."""
import json
from pathlib import Path
QA=Path(__file__).resolve().parent
old,new=[json.loads((QA/(s+'-video.json')).read_text()) for s in ['old','smooth']]
def step(sample):return sample['signed_px_step']['mean']
result={'old':dict(fps=old['fps'],mean_px_per_frame=step(old),speed_px_per_second=old['mean_px_per_second'],samples=old['frames']-1),
        'new':dict(fps=new['fps'],mean_px_per_frame=step(new),speed_px_per_second=new['mean_px_per_second'],samples=new['frames']-1),
        'step_reduction_percent':100*(1-step(new)/step(old)),
        'speed_change_percent':100*(new['mean_px_per_second']/old['mean_px_per_second']-1),
        'new_near_stationary_steps':new['near_stationary_steps_under_0.25px'],
        'new_reversed_steps':new['reversed_steps'],'window':'first two seconds: frames 0–47 vs frames 0–119'}
(QA/'video-comparison.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
print(json.dumps(result,indent=2))

