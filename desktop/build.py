"""One Windows build path for both release and test targets."""
from pathlib import Path
import subprocess
import sys

root = Path(__file__).resolve().parent
target = ["test"] if "--test" in sys.argv else []
sys.exit(subprocess.call([str(root / "Build.cmd"), *target], cwd=root))
