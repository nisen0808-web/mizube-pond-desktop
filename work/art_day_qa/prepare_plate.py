"""Embed the chosen background for Canvas pixel access from Windows file URLs."""
from base64 import b64encode
from pathlib import Path

project=Path(__file__).resolve().parents[2]/"art_day"
picture=(project/"plate.jpg").read_bytes()
result="window.POND_PLATE='data:image/jpeg;base64,"+b64encode(picture).decode("ascii")+"';\n"
detail=project/"plate-detail.jpg"
if detail.exists():
    result+="window.POND_HD_PLATE='data:image/jpeg;base64,"+b64encode(detail.read_bytes()).decode("ascii")+"';\n"
(project/"background.js").write_text(result,encoding="ascii",newline="\n")
