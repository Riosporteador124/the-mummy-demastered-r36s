using System;
using System.IO;
internal static class MummyPatch
{
    public static int Main(string[] args)
    {
        if (args.Length==1 && args[0]=="--check")
        {
            Console.WriteLine(typeof(Mono.Cecil.ModuleDefinition).Assembly.FullName);
            return 0;
        }
        if (args.Length!=2 || File.Exists(args[1])) return 2;
        PortAssembly.Patch(args[0], args[1]);
        return 0;
    }
}
