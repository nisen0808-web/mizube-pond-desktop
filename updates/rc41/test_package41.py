"""An archive fixture, deliberately without production assets or executables."""
from io import BytesIO
from pathlib import Path
import tempfile
import zipfile
import package41


def test():
    fixture = BytesIO()
    blob = bytes(range(256))*1000
    with zipfile.ZipFile(fixture, "w") as src:
        for name in package41.TEXT:
            if name.endswith("Host.cs"):
                value = Path("../rc25/Host24.fixture").read_text(encoding="utf-8")
                value += "\n" + Path("../rc31/Host31.fixture").read_text(encoding="utf-8")
                value += "\n" + Path("../rc32/Host32.fixture").read_text(encoding="utf-8")
                value += "\n" + Path("../rc37/Host37.fixture").read_text(encoding="utf-8")
            elif Path(name).name in {"RenderPasses.cs","GpuMemorySample.cs","SaverShow.cs","OutputTiming.cs","LoadGuard.cs","Gpu.cs","TileScene.cs","DeviceRecovery.cs","Scene.cs","Scene.hlsl","TextureLoading.cs","PlaybackPolicy.cs"}:
                value = "\ufeff" + (Path("../reference") / Path(name).name).read_text(encoding="utf-8-sig").replace("\n","\r\n")
            elif name.endswith("Coverage.cs"):
                value = Path("../reference/Coverage.cs").read_text(encoding="utf-8")
            elif name.endswith("DesktopPower.cs"):
                value = Path("../reference/DesktopPower.cs").read_text(encoding="utf-8")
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
        package41.build(fixture, out)
        with zipfile.ZipFile(out) as result:
            assert result.testzip() is None
            assert result.read("desktop/assets/pixels.bin") == blob
            assert b"3.1.0-rc.41" in result.read("desktop/src/Program.cs")
            assert b"DetachedSleep25.Due" in result.read("desktop/src/Host.cs")
            assert result.read("desktop/使用说明.txt").decode("utf-8").startswith("\ufeff3.1 RC41")
            assert b"SaverRest26.Wait(stop)" in result.read("desktop/src/Host.cs")
            assert b"SaverSignalsReady26" in result.read("desktop/src/DesktopPower.cs")
            assert b"HoldDark27(now)" in result.read("desktop/src/Host.cs")
            assert b"RecheckSession27" in result.read("desktop/src/DesktopPower.cs")
            assert b"WaitDark27" in result.read("desktop/src/SaverRest26.cs")
            assert b"ReadKind28" in result.read("desktop/src/Coverage.cs")
            assert b"limitDue29" in result.read("desktop/src/DesktopPower.cs")
            assert b"LocalProcess29.Id" in result.read("desktop/src/Coverage.cs")
            assert b"ComplexHit30" in result.read("desktop/src/Coverage.cs")
            assert b"DeleteRegion30(region30)" in result.read("desktop/src/Coverage.cs")
            assert len(result.namelist()) == 28
            assert b"watch38.Stage(2);" in result.read("desktop/src/Gpu.cs")
            assert b"mode+=renderer.Stall38" in result.read("desktop/src/Host.cs")
            assert b"retry40.Allowed(now)" in result.read("desktop/src/SaverShow.cs")
            assert b"Snapshot39(" in result.read("desktop/src/GpuMemorySample.cs")
            assert b"reverse39" in result.read("desktop/src/RenderPasses.cs")
            assert b"if(mask==0)" in result.read("desktop/src/Scene.hlsl")
            assert b"renderer.Cooling35" in result.read("desktop/src/Host.cs")
            assert b"renderer.Pressure36" in result.read("desktop/src/Host.cs")
            host = result.read("desktop/src/Host.cs")
            assert b"ParkedIdle33()" in host and b"!renderer.WindowDecodePending && saverSleepUntil==0" in host
            assert b"parkedHandoff33 && layer!=null" in host and b"windowPoll=0;" in host
            assert b"recoverySeconds33" in result.read("desktop/src/LoadGuard.cs")
            assert b"PollDeadline32(now," in result.read("desktop/src/Host.cs")
            assert b"Remaining32(clock.Now" in result.read("desktop/src/Host.cs")
            assert b"Store32(d);" in result.read("desktop/src/TextureLoading.cs")
            for name, marker in [("Gpu.cs",b"EnsureScale32(w,h)"),("Gpu.cs",b"Monitor36();"),("Gpu.cs",b"PrimaryWait35();"),
                                 ("DeviceRecovery.cs",b"fresh.InheritPlan35(original);"),("OutputTiming.cs",b"ResetTiming35();watch36=null;"),("TileScene.cs",b"PixelBudget=InitialBudget"),
                                 ("DeviceRecovery.cs",b"DropSky32();"),("TextureLoading.cs",b"CopyRegion32"),
                                 ("Scene.cs",b"scaleX-2f/this.width"),("Scene.hlsl",b"if(crest>0)"),
                                 ("TextureLoading.cs",b"BatchCount31(sizes31"),("PlaybackPolicy.cs",b"gap>6")]:
                content = result.read("desktop/src/" + name)
                assert marker in content and content.startswith(b"\xef\xbb\xbf")
                assert b"\n" not in content.replace(b"\r\n",b"")
            assert b"Renderer.QuietCap31" in result.read("desktop/src/Host.cs")
            assert b"SaverRest26.WaitIdle31" in result.read("desktop/src/Host.cs")
            assert b"bool WaitIdle31" in result.read("desktop/src/SaverRest26.cs")
        try:
            package41.main(out)
        except ValueError as exc:
            assert "unmodified" in str(exc)
        else:
            raise AssertionError("wrong input accepted")
    print("PASS source archive fixture, unchanged bytes, RC41 identity and SHA guard")


if __name__ == "__main__":
    test()
