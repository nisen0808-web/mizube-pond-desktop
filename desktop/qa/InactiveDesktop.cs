// Included only by CheckGpu.cmd --inactive. Real devices, texture loading,
// draws and swap chains. Simulate only visibility after testing rejection.
using System;
static class InactiveDesktop {
    static int simulated;
    internal static void SimulateVisible(){
        Console.WriteLine("SIMULATION: inactive desktop, model visible first Present after OCCLUDED. No scan-out claim.");
        Renderer.TestPresentResult=delegate(int status){
            if(status!=0x087A0001)return status; // never turn an error into success
            if(++simulated==1)Console.WriteLine("DXGI_STATUS_OCCLUDED observed. Using simulated visibility.");
            return 0;
        };
    }
}
