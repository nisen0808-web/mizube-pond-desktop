"""Make a chat-sized image from the real 7680-pixel browser capture."""
from pathlib import Path
from PIL import Image

outputs=Path(__file__).resolve().parents[2]/"outputs"
with Image.open(outputs/"Mizube_Daylight_7680x2160.jpg") as frame:
    assert frame.size==(7680,2160)
    frame.resize((1920,540),Image.Resampling.LANCZOS).save(
        outputs/"Mizube_Daylight_Preview.jpg",
        format="JPEG",quality=95,subsampling=0,optimize=True)
