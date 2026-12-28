using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;

static class PortAssembly
{
    private const string OriginalSha = "35A1E7F24A70F0AE8DE20D9B18E20B3E2012CE079F97D6F6A126562EC5FD66FD";

    internal static void Patch(string source, string destination)
    {
        if (Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(source))) != OriginalSha)
            throw new InvalidDataException("Unexpected Assembly-CSharp.dll revision.");

        using var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(source))!);
        using var assembly = AssemblyDefinition.ReadAssembly(source, new ReaderParameters { AssemblyResolver = resolver });
        var module = assembly.MainModule;
        var startup = module.GetType("Startup").Methods.Single(m => m.Name == "Init");
        var client = FindCall(startup, "Black/AppServices/Steam/Client", "MakeRef");
        if (client.Previous.OpCode != OpCodes.Ldc_I4 || (int)client.Previous.Operand != 630310)
            throw new InvalidDataException("Unexpected Steam initialization sequence.");
        client.Previous.OpCode = OpCodes.Nop;
        client.Previous.Operand = null;
        client.OpCode = OpCodes.Ldnull;
        client.Operand = null;

        UseMethod(module, startup, "Black/AppServices/Steam", "MakeAccountRef",
                  "Black/AppServices/Null", "MakeAccountRef");
        var achievements = module.GetType("Achievements").Methods.Single(m => m.Name == "Reset");
        UseMethod(module, achievements, "Black/AppServices/Steam", "MakeAchievementServiceRef",
                  "Black/AppServices/Null", "MakeAchievementServiceRef");
        var save = module.GetType("SaveGame").Methods.Single(m => m.Name == "Reset" && m.Parameters.Count == 1);
        UseMethod(module, save, "Black/Persist/SteamUserStorage", "MakeRef",
                  "Black/Persist/AppStorage", "MakeRef_ExeFolder");
        assembly.Write(destination);
        Console.WriteLine("Prepared local account, achievements and save routing.");
    }

    private static Instruction FindCall(MethodDefinition from, string type, string name) =>
        from.Body.Instructions.Single(i => i.OpCode == OpCodes.Call && i.Operand is MethodReference call &&
                                           call.DeclaringType.FullName == type && call.Name == name);

    private static void UseMethod(ModuleDefinition module, MethodDefinition from, string oldType, string oldName,
                                  string newType, string newName)
    {
        var call = FindCall(from, oldType, oldName);
        var previous = (MethodReference)call.Operand;
        var next = module.GetType(newType).Methods.Single(m => m.Name == newName);
        if (!next.IsStatic || next.ReturnType.FullName != previous.ReturnType.FullName ||
            !next.Parameters.Select(p => p.ParameterType.FullName)
                .SequenceEqual(previous.Parameters.Select(p => p.ParameterType.FullName)))
            throw new InvalidDataException("Incompatible local service method.");
        call.Operand = next;
    }
}
