using Mono.Cecil;
using Mono.Cecil.Cil;
using System.Security.Cryptography;
using static Mono.Cecil.Cil.OpCodes;

// Build-time patch for the R3 managed assembly. No dependency on the build host at runtime.
static class Frame
{
    const string Reference = "86a40c7a8437def169c6dfd6ef32d856cd583aef7e5e22a3afa1de481c61a78a";
    const string Namespace = "Com.LuisPedroFonseca.ProCamera2D.";
    static MethodDefinition Method(TypeDefinition t, string name) => t.Methods.Single(x=>x.Name==name);
    static FieldDefinition Field(TypeDefinition t, string name) => t.Fields.Single(x=>x.Name==name);
    static MethodReference Ref(MethodDefinition m,string name) =>
        m.Body.Instructions.Select(x=>x.Operand).OfType<MethodReference>().First(x=>x.Name==name);
    static MethodDefinition Add(TypeDefinition t, string name, params TypeReference[] args)
    {
        var m = new MethodDefinition(name,MethodAttributes.Assembly|MethodAttributes.HideBySig,t.Module.TypeSystem.Void);
        foreach (var arg in args) m.Parameters.Add(new ParameterDefinition(arg));
        t.Methods.Add(m);
        m.Body.InitLocals=true;
        return m;
    }
    public static void Main(string[] args)
    {
        if (args.Length!=2 || Path.GetFullPath(args[0])==Path.GetFullPath(args[1]))
            throw new ArgumentException("Frame <R3.dll> <output.dll>");
        var original=File.ReadAllBytes(args[0]);
        if (Convert.ToHexString(SHA256.HashData(original)).ToLowerInvariant()!=Reference)
            throw new InvalidDataException("Unexpected R3 input");
        var resolver=new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(Path.GetFullPath(Path.GetDirectoryName(args[0])??"."));
        using var module=ModuleDefinition.ReadModule(new MemoryStream(original),new ReaderParameters{AssemblyResolver=resolver});
        var main=module.GetType("MummyCamera");
        var pc=module.GetType(Namespace+"ProCamera2D");
        var par=module.GetType(Namespace+"ProCamera2DParallax");
        var bounds=module.GetType(Namespace+"ProCamera2DNumericBoundaries");
        var single=module.TypeSystem.Single;
        var start=Method(main,"Start");
        var set=Method(pc,"SetScreenSize");
        var aspect=Ref(set,"get_aspect");
        var layers=Ref(Method(pc,"set_Rect"),"GetComponentInChildren");
        var vy=Method(pc,"ResetSize").Body.Instructions.Select(x=>x.Operand)
            .OfType<FieldReference>().Single(x=>x.Name=="y");
        var initial=Field(pc,"_startScreenSizeInWorldCoordinates");

        // Match the parallax reference to the new resting size before gameplay.
        // Keep the original speed factors and all in-game zoom effects.
        var sync=Add(par,"PortSyncRoomSize",single);
        var z=sync.Body.GetILProcessor();
        z.Emit(Ldarg_0); z.Emit(Ldarg_1); z.Emit(Stfld,Field(par,"_initialOrtographicSize"));
        z.Emit(Ldarg_0); z.Emit(Ldc_R4,0f); z.Emit(Call,Method(par,"PostMove")); z.Emit(Ret);

        var fit=Add(pc,"PortFitRoom43",bounds);
        var il=fit.Body.GetILProcessor();
        var end=il.Create(Ret);
        fit.Body.Variables.Add(new VariableDefinition(single)); // panel aspect
        fit.Body.Variables.Add(new VariableDefinition(single)); // new half height
        fit.Body.Variables.Add(new VariableDefinition(par));
        // Select ordinary gameplay only. Protect cutscenes, square panels and widescreen.
        // Unity derives this value by subtracting two ViewportToWorldPoint vectors.
        // Allow for single-precision rounding at large map coordinates.
        il.Emit(Ldarg_0); il.Emit(Ldflda,initial); il.Emit(Ldfld,vy); il.Emit(Stloc_1);
        il.Emit(Ldloc_1); il.Emit(Ldc_R4,16.865f); il.Emit(Blt_Un,end);
        il.Emit(Ldloc_1); il.Emit(Ldc_R4,16.885f); il.Emit(Bgt_Un,end);
        il.Emit(Ldarg_0); il.Emit(Ldfld,Field(pc,"GameCamera")); il.Emit(Callvirt,aspect); il.Emit(Stloc_0);
        il.Emit(Ldloc_0); il.Emit(Ldc_R4,1.25f); il.Emit(Blt_Un,end);
        il.Emit(Ldloc_0); il.Emit(Ldc_R4,16f/9f); il.Emit(Bge_Un,end);
        // 30 units is the authored width at 16:9. At 640x480 this gives 30 x 22.5.
        // Retain the existing view if the extra height would reveal outside the map.
        il.Emit(Ldarg_1); il.Emit(Ldfld,Field(bounds,"RightBoundary"));
        il.Emit(Ldarg_1); il.Emit(Ldfld,Field(bounds,"LeftBoundary")); il.Emit(Sub);
        il.Emit(Ldc_R4,30f); il.Emit(Blt_Un,end);
        il.Emit(Ldc_R4,15f); il.Emit(Ldloc_0); il.Emit(Div); il.Emit(Stloc_1);
        il.Emit(Ldarg_1); il.Emit(Ldfld,Field(bounds,"TopBoundary"));
        il.Emit(Ldarg_1); il.Emit(Ldfld,Field(bounds,"BottomBoundary")); il.Emit(Sub);
        il.Emit(Ldloc_1); il.Emit(Ldc_R4,2f); il.Emit(Mul); il.Emit(Blt_Un,end);
        // Keep tracking, constraints, warps and ResetSize in the same coordinate system.
        il.Emit(Ldarg_0); il.Emit(Ldloc_1); il.Emit(Call,set);
        il.Emit(Ldarg_0); il.Emit(Ldarg_0); il.Emit(Ldfld,Field(pc,"_screenSizeInWorldCoordinates")); il.Emit(Stfld,initial);
        il.Emit(Ldarg_0); il.Emit(Call,layers); il.Emit(Stloc_2);
        il.Emit(Ldloc_2); il.Emit(Brfalse,end);
        il.Emit(Ldloc_2); il.Emit(Ldloc_1); il.Emit(Callvirt,sync);
        il.Append(end);

        // Only the branch that actually initialized all four camera bounds reaches this hook.
        var after=start.Body.Instructions.Single(x=>x.OpCode==Stfld && x.Operand==Field(main,"boundsAnimator")).Next;
        var hook=start.Body.GetILProcessor();
        hook.InsertBefore(after,hook.Create(Ldarg_0));
        hook.InsertBefore(after,hook.Create(Ldfld,Field(main,"proCamera2D")));
        hook.InsertBefore(after,hook.Create(Ldarg_0));
        hook.InsertBefore(after,hook.Create(Ldfld,Field(main,"boundsComponent")));
        hook.InsertBefore(after,hook.Create(Callvirt,fit));
        module.Write(args[1]);
        using var check=ModuleDefinition.ReadModule(args[1]);
        if (check.AssemblyReferences.Count!=module.AssemblyReferences.Count ||
            !Method(check.GetType("MummyCamera"),"Start").Body.Instructions.Any(x=>x.Operand is MethodReference r && r.Name==fit.Name))
            throw new InvalidDataException("Missing camera hook");
        Console.WriteLine("R3 / 4:3: "+Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(args[1]))));
    }
}
