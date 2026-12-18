"""An archive fixture, deliberately without production assets or executables."""
from io import BytesIO
from pathlib import Path
import tempfile
import zipfile
import package25


def test():
    fixture = BytesIO()
    blob = bytes(range(256))*1000
    with zipfile.ZipFile(fixture, "w") as src:
        for name in package25.TEXT:
            if name.endswith("Host.cs"):
                value = Path("Host24.fixture").read_text(encoding="utf-8")
            elif name.endswith("Program.cs"):
                value = '[assembly: AssemblyInformationalVersion("3.1.0-rc.24")]'
            elif name.endswith(".cs"):
                value = 'modern=version=="3.1.0-rc.24";'
            elif name.endswith(".cmd"):
                value = "@echo off\r\nexit /b 0\r\n"
            else:
                value = "\ufeff3.1 RC24 候选版\r\n原文\r\n"
            src.writestr(name, value.encode("utf-8"))
        src.writestr("desktop/assets/pixels.bin", blob)
    with tempfile.TemporaryDirectory() as temp:
        out = Path(temp) / "fixture.zip"
        package25.build(fixture, out)
        with zipfile.ZipFile(out) as result:
            assert result.testzip() is None
            assert result.read("desktop/assets/pixels.bin") == blob
            assert b"3.1.0-rc.25" in result.read("desktop/src/Program.cs")
            assert b"DetachedSleep25.Due" in result.read("desktop/src/Host.cs")
            assert result.read("desktop/使用说明.txt").decode("utf-8").startswith("\ufeff3.1 RC25")
            assert len(result.namelist()) == 12
        try:
            package25.main(out)
        except ValueError as exc:
            assert "unmodified" in str(exc)
        else:
            raise AssertionError("wrong input accepted")
    print("PASS source archive fixture, unchanged bytes, RC25 identity and SHA guard")


if __name__ == "__main__":
    test()
