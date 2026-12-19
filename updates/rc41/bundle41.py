"""Collect the source-only developer kit from this repository, with no binaries."""
from pathlib import Path
import shutil
import sys

root = Path(__file__).resolve().parents[2]
target = Path(sys.argv[1])
target.mkdir()
files = {
    'rc25': 'patch.cjs Host24.fixture YieldToSaver.cs.inc PowerStep.cs.inc DetachedSleep25.cs DetachedSleepTest25.cs PowerOverlap25.cs',
    'rc26': 'patch26.cjs PowerStep.cs.inc YieldToSaver.cs.inc Signals.cs.inc SaverRest26.cs SaverRestTest26.cs',
    'rc27': 'patch27.cjs HoldDark27.cs.inc SessionWatch.cs.inc SessionPower.cs.inc SaverRest26.cs Verify.cmd verify27.cjs HandoffTrace.cs.in IdleChecks.cs.inc SessionProbe27.cs package27.py test_package27.py',
    'rc28': 'patch28.cjs Coverage28.cs Compare28.cs BuildChecks.cjs Verify.cmd package28.py test_package28.py README.md',
    'rc29': 'patch29.cjs Coverage29.cs Limit29.cs.inc BuildChecks.cjs WindowChecks29.cs PowerChecks29.cs Verify.cmd package29.py test_package29.py README.md',
    'rc30': 'patch30.cjs Coverage30.cs RegionChecks30.cs BuildChecks.cjs Verify.cmd package30.py test_package30.py README.md',
    'rc31': 'patch31.cjs edit31.cjs Host31.fixture Verify.cmd package31.py test_package31.py README.md Probe31.cs',
    'rc32': 'patch32.cjs edit32.cjs Host32.fixture Chains32.cs.inc Verify.cmd package32.py test_package32.py README.md Lifetime32.cs Probe32.cs',
    'rc33': 'patch33.cjs edit33.cjs Verify.cmd verify33.cjs Idle33.cs.inc Stability33.cs Soak33.cs Soak33.cmd package33.py test_package33.py README.md',
    'rc34': 'patch34.cjs package34.py test_package34.py integrate34.py Identity34.cs README.md',
    'rc37': 'patch37.cjs edit37.cjs Host37.fixture Timing35.cs.inc Memory36.cs.inc package37.py test_package37.py integrate37.py Identity37.cs README.md Window37.cs Window37.cmd',
    'rc41': 'patch41.cjs edit41.cjs Watch38.cs.inc Sample39.cs.inc Retry40.cs.inc package41.py test_package41.py integrate41.py Identity41.cs README.md Window41.cs Window41.cmd',
}
for folder, manifest in files.items():
    (target / folder).mkdir()
    for name in manifest.split():
        shutil.copyfile(root / 'updates' / folder / name, target / folder / name)
(target / 'reference').mkdir()
for name in ('Coverage.cs','DesktopPower.cs','TextureLoading.cs','Scene.hlsl','Scene.cs','PlaybackPolicy.cs','Gpu.cs','DeviceRecovery.cs','TileScene.cs','LoadGuard.cs','OutputTiming.cs','GpuMemorySample.cs','RenderPasses.cs','SaverShow.cs'):
    shutil.copyfile(root / 'desktop' / 'src' / name,target / 'reference' / name)
shutil.copyfile(target / 'rc41' / 'README.md',target / 'README.md')
print('Collected source files:',sum(p.is_file() for p in target.rglob('*')))
