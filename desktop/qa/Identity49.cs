using System;
using System.Reflection;
class Identity49 {
    static int Main(string[] args){
        if(args.Length!=1)return 2;
        var asm=Assembly.ReflectionOnlyLoadFrom("Mizube.exe");
        foreach(var a in CustomAttributeData.GetCustomAttributes(asm)){
            if(a.Constructor.DeclaringType==typeof(AssemblyInformationalVersionAttribute)
                || a.Constructor.DeclaringType.FullName=="System.Reflection.AssemblyInformationalVersionAttribute"){
                string version=(string)a.ConstructorArguments[0].Value;
                Console.WriteLine("Product identity "+version);
                return version==args[0]?0:1;
            }
        }
        return 3;
    }
}
