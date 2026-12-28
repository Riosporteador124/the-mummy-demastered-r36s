using Mono.Cecil;
using Mono.Cecil.Cil;
using System.Security.Cryptography;

// Work on a separate copy of the already converted Unity 5.5.3p4 assemblies.
static class OptimizePrepared
{
    static readonly Dictionary<Code, OpCode> WideBranch = new()
    {
        [Code.Br_S] = OpCodes.Br, [Code.Brfalse_S] = OpCodes.Brfalse, [Code.Brtrue_S] = OpCodes.Brtrue,
        [Code.Beq_S] = OpCodes.Beq, [Code.Bge_S] = OpCodes.Bge, [Code.Bgt_S] = OpCodes.Bgt,
        [Code.Ble_S] = OpCodes.Ble, [Code.Blt_S] = OpCodes.Blt, [Code.Bne_Un_S] = OpCodes.Bne_Un,
        [Code.Bge_Un_S] = OpCodes.Bge_Un, [Code.Bgt_Un_S] = OpCodes.Bgt_Un,
        [Code.Ble_Un_S] = OpCodes.Ble_Un, [Code.Blt_Un_S] = OpCodes.Blt_Un, [Code.Leave_S] = OpCodes.Leave,
    };
    static void WidenBranches(MethodBody b)
    {
        foreach (var ins in b.Instructions)
            if (WideBranch.TryGetValue(ins.OpCode.Code, out var wide)) ins.OpCode = wide;
    }
    static readonly string[] effects = ("Antialiasing Bloom BloomAndFlares BloomOptimized " +
        "BlurOptimized CameraMotionBlur DepthOfField DepthOfFieldDeprecated GlobalFog MotionBlur " +
        "NoiseAndGrain ScreenSpaceAmbientObscurance ScreenSpaceAmbientOcclusion SunShafts " +
        "VignetteAndChromaticAberration").Split(' ');
    const string camera = "Com.LuisPedroFonseca.ProCamera2D.ProCamera2DLetterbox";
    static readonly string[] settings = {"set_vSyncCount", "set_antiAliasing", "set_pixelLightCount", "set_shadows"};
    static void Check(bool ok, string reason) { if (!ok) throw new InvalidDataException(reason); }

    static void SkipPass(TypeDefinition type)
    {
        var render = type.Methods.Single(m => m.Name == "OnRenderImage");
        Check(render.HasBody && !render.IsVirtual && render.Parameters.Count == 2 &&
              render.Parameters.All(p => p.ParameterType.FullName == "UnityEngine.RenderTexture"), type.FullName);
        render.Name = "InactiveImagePass";
    }

    static TypeReference RemapType(TypeReference tr, ModuleDefinition dst, TypeDefinition clonedHelper,
        Dictionary<string, TypeDefinition> selfTypes)
    {
        if (tr == null) return null!;
        if (tr is ByReferenceType br) return new ByReferenceType(RemapType(br.ElementType, dst, clonedHelper, selfTypes));
        if (tr is ArrayType ar) return new ArrayType(RemapType(ar.ElementType, dst, clonedHelper, selfTypes), ar.Rank);
        if (tr is GenericInstanceType git)
        {
            var elem = RemapType(git.ElementType, dst, clonedHelper, selfTypes);
            var ng = new GenericInstanceType(elem);
            foreach (var a in git.GenericArguments) ng.GenericArguments.Add(RemapType(a, dst, clonedHelper, selfTypes));
            return ng;
        }
        if (tr is GenericParameter) return tr;
        if (tr.FullName == clonedHelper.FullName) return clonedHelper;
        if (tr.Scope is AssemblyNameReference anr && anr.Name == "Assembly-CSharp")
        {
            Check(selfTypes.TryGetValue(tr.FullName, out var local), "Missing self type: " + tr.FullName);
            return local!;
        }
        return dst.ImportReference(tr);
    }

    static FieldReference RemapField(FieldReference fr, ModuleDefinition dst, TypeDefinition clonedHelper,
        Dictionary<string, TypeDefinition> selfTypes, Dictionary<string, FieldDefinition> helperFields)
    {
        if (fr.DeclaringType.FullName == clonedHelper.FullName)
            return helperFields[fr.Name];
        if (fr.DeclaringType.Scope is AssemblyNameReference anr && anr.Name == "Assembly-CSharp")
        {
            var td = selfTypes[fr.DeclaringType.FullName];
            return td.Fields.Single(f => f.Name == fr.Name);
        }
        var decl = RemapType(fr.DeclaringType, dst, clonedHelper, selfTypes);
        var ftype = RemapType(fr.FieldType, dst, clonedHelper, selfTypes);
        return dst.ImportReference(new FieldReference(fr.Name, ftype, decl));
    }

    static MethodReference RemapMethod(MethodReference mr, ModuleDefinition dst, TypeDefinition clonedHelper,
        Dictionary<string, TypeDefinition> selfTypes, Dictionary<string, MethodDefinition> helperMethods)
    {
        if (mr is GenericInstanceMethod gim)
        {
            var elem = RemapMethod(gim.ElementMethod, dst, clonedHelper, selfTypes, helperMethods);
            var ng = new GenericInstanceMethod(elem);
            foreach (var a in gim.GenericArguments) ng.GenericArguments.Add(RemapType(a, dst, clonedHelper, selfTypes));
            return ng;
        }
        if (mr.DeclaringType.FullName == clonedHelper.FullName)
            return helperMethods[mr.FullName];
        if (mr.DeclaringType.Scope is AssemblyNameReference anr && anr.Name == "Assembly-CSharp")
        {
            var td = selfTypes[mr.DeclaringType.FullName];
            return td.Methods.Single(x => x.Name == mr.Name && x.Parameters.Count == mr.Parameters.Count &&
                x.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(mr.Parameters.Select(p => p.ParameterType.FullName)));
        }
        var decl = RemapType(mr.DeclaringType, dst, clonedHelper, selfTypes);
        var ret = RemapType(mr.ReturnType, dst, clonedHelper, selfTypes);
        var nm = new MethodReference(mr.Name, ret, decl)
        {
            HasThis = mr.HasThis,
            ExplicitThis = mr.ExplicitThis,
            CallingConvention = mr.CallingConvention
        };
        foreach (var gp in mr.GenericParameters)
            nm.GenericParameters.Add(new GenericParameter(gp.Name, nm));
        foreach (var p in mr.Parameters)
            nm.Parameters.Add(new ParameterDefinition(p.Name, p.Attributes, RemapType(p.ParameterType, dst, clonedHelper, selfTypes)));
        return dst.ImportReference(nm);
    }

    static TypeDefinition CloneHelperInto(ModuleDefinition dst, string helperDllPath)
    {
        using var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(helperDllPath))!);
        using var hmod = ModuleDefinition.ReadModule(helperDllPath, new ReaderParameters { AssemblyResolver = resolver });
        var srcType = hmod.GetType("MummyPerfOpt");
        Check(srcType != null, "MummyPerfOpt type not found in " + helperDllPath);

        var selfTypes = new Dictionary<string, TypeDefinition>();
        void CollectTypes(IEnumerable<TypeDefinition> ts)
        {
            foreach (var t in ts) { selfTypes[t.FullName] = t; CollectTypes(t.NestedTypes); }
        }
        CollectTypes(dst.Types);

        var dstType = new TypeDefinition("", "MummyPerfOpt",
            TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed | TypeAttributes.BeforeFieldInit,
            dst.TypeSystem.Object);
        dst.Types.Add(dstType);

        var helperFields = new Dictionary<string, FieldDefinition>();
        foreach (var f in srcType!.Fields)
        {
            var nf = new FieldDefinition(f.Name, f.Attributes, RemapType(f.FieldType, dst, dstType, selfTypes));
            dstType.Fields.Add(nf);
            helperFields[f.Name] = nf;
        }

        var helperMethods = new Dictionary<string, MethodDefinition>();
        foreach (var m in srcType.Methods)
        {
            var nm = new MethodDefinition(m.Name, m.Attributes, RemapType(m.ReturnType, dst, dstType, selfTypes));
            foreach (var p in m.Parameters)
                nm.Parameters.Add(new ParameterDefinition(p.Name, p.Attributes, RemapType(p.ParameterType, dst, dstType, selfTypes)));
            dstType.Methods.Add(nm);
            helperMethods[m.FullName] = nm;
        }

        foreach (var sm in srcType.Methods)
        {
            var dm = helperMethods[sm.FullName];
            if (!sm.HasBody) continue;
            WidenBranches(sm.Body);
            var db = new MethodBody(dm) { InitLocals = sm.Body.InitLocals, MaxStackSize = sm.Body.MaxStackSize };
            foreach (var v in sm.Body.Variables)
                db.Variables.Add(new VariableDefinition(RemapType(v.VariableType, dst, dstType, selfTypes)));

            var map = new Dictionary<Instruction, Instruction>();
            foreach (var ins in sm.Body.Instructions)
            {
                Instruction ni;
                if (ins.Operand == null) ni = Instruction.Create(ins.OpCode);
                else if (ins.Operand is sbyte sb) ni = Instruction.Create(ins.OpCode, sb);
                else if (ins.Operand is byte b) ni = Instruction.Create(ins.OpCode, b);
                else if (ins.Operand is int i32) ni = Instruction.Create(ins.OpCode, i32);
                else if (ins.Operand is long i64) ni = Instruction.Create(ins.OpCode, i64);
                else if (ins.Operand is float f32) ni = Instruction.Create(ins.OpCode, f32);
                else if (ins.Operand is double f64) ni = Instruction.Create(ins.OpCode, f64);
                else if (ins.Operand is string s) ni = Instruction.Create(ins.OpCode, s);
                else if (ins.Operand is VariableDefinition vd) ni = Instruction.Create(ins.OpCode, db.Variables[vd.Index]);
                else if (ins.Operand is ParameterDefinition pd) ni = Instruction.Create(ins.OpCode, dm.Parameters[pd.Index]);
                else if (ins.Operand is TypeReference tr) ni = Instruction.Create(ins.OpCode, RemapType(tr, dst, dstType, selfTypes));
                else if (ins.Operand is FieldReference fr) ni = Instruction.Create(ins.OpCode, RemapField(fr, dst, dstType, selfTypes, helperFields));
                else if (ins.Operand is MethodReference mr) ni = Instruction.Create(ins.OpCode, RemapMethod(mr, dst, dstType, selfTypes, helperMethods));
                else if (ins.Operand is Instruction) ni = Instruction.Create(ins.OpCode, Instruction.Create(OpCodes.Nop));
                else if (ins.Operand is Instruction[] sw) ni = Instruction.Create(ins.OpCode, new Instruction[sw.Length]);
                else throw new NotSupportedException("Unsupported IL operand: " + ins.Operand.GetType().FullName);
                map[ins] = ni;
                db.Instructions.Add(ni);
            }
            foreach (var ins in sm.Body.Instructions)
            {
                var ni = map[ins];
                if (ins.Operand is Instruction tgt) ni.Operand = map[tgt];
                else if (ins.Operand is Instruction[] sw) ni.Operand = sw.Select(x => map[x]).ToArray();
            }
            dm.Body = db;
        }
        return dstType;
    }

    static void Optimize(ModuleDefinition m, ModuleDefinition unity, bool first, string helperDllPath)
    {
        if (first)
        {
            foreach (var effect in effects) SkipPass(m.GetType("UnityStandardAssets.ImageEffects." + effect));
            return;
        }
        SkipPass(m.GetType(camera));
        var events = m.GetType("MummyAnalytics").Methods.Where(x => x.Name == "Event").ToArray();
        Check(events.Length == 2, "Unexpected analytics version");
        foreach (var method in events)
        {
            Check(method.HasBody && method.ReturnType.FullName == "System.Void", method.FullName);
            method.Body = new MethodBody(method);
            method.Body.GetILProcessor().Emit(OpCodes.Ret);
        }
        var init = m.GetType("Startup").Methods.Single(x => x.Name == "Init");
        var firstOp = init.Body.Instructions[0];
        var il = init.Body.GetILProcessor();
        foreach (var name in settings)
        {
            var api = unity.GetType("UnityEngine.QualitySettings").Methods.Single(x => x.Name == name);
            Check(api.IsPublic && api.IsStatic && api.Parameters.Count == 1, name);
            il.InsertBefore(firstOp, il.Create(OpCodes.Ldc_I4_0));
            il.InsertBefore(firstOp, il.Create(OpCodes.Call, m.ImportReference(api)));
        }
        // Cap Time.maximumDeltaTime = 0.05f (3 fixed steps max per frame) to break FixedUpdate death spirals.
        var setMaxDt = unity.GetType("UnityEngine.Time").Methods.Single(x => x.Name == "set_maximumDeltaTime");
        il.InsertBefore(firstOp, il.Create(OpCodes.Ldc_R4, 0.05f));
        il.InsertBefore(firstOp, il.Create(OpCodes.Call, m.ImportReference(setMaxDt)));

        if (string.IsNullOrEmpty(helperDllPath)) return;
        var opt = CloneHelperInto(m, helperDllPath);
        MethodDefinition OptM(string name) => opt.Methods.Single(x => x.Name == name);

        // 1. No-op DebugEx.DebugDraw* and redirect all UnityEngine.Debug::DrawLine / DrawRay calls.
        var debugEx = m.GetType("DebugEx");
        int debugExCount = 0;
        foreach (var dm in debugEx.Methods.Where(x => x.Name.StartsWith("DebugDraw") && x.HasBody))
        {
            dm.Body = new MethodBody(dm);
            dm.Body.GetILProcessor().Emit(OpCodes.Ret);
            debugExCount++;
        }
        Check(debugExCount == 4, "Expected 4 DebugEx.DebugDraw* methods");

        var noop2 = OptM("NoopDraw2");
        var noop3 = OptM("NoopDraw3");
        var noop4 = OptM("NoopDraw4");
        int drawReplaced = 0;
        foreach (var t in m.GetTypes())
        {
            if (t == opt) continue;
            foreach (var meth in t.Methods)
            {
                if (!meth.HasBody) continue;
                foreach (var ins in meth.Body.Instructions)
                {
                    if (ins.OpCode == OpCodes.Call && ins.Operand is MethodReference mr &&
                        mr.DeclaringType.FullName == "UnityEngine.Debug" &&
                        (mr.Name == "DrawLine" || mr.Name == "DrawRay"))
                    {
                        if (mr.Parameters.Count == 2) { ins.Operand = noop2; drawReplaced++; }
                        else if (mr.Parameters.Count == 3) { ins.Operand = noop3; drawReplaced++; }
                        else if (mr.Parameters.Count == 4) { ins.Operand = noop4; drawReplaced++; }
                    }
                }
            }
        }
        Console.WriteLine($"  Redirected {drawReplaced} Debug.DrawLine/DrawRay call sites and {debugExCount} DebugEx methods.");

        // 2. SmartCollider2D::_GetClosestHitInfo2D -> MummyPerfOpt.GetClosestHitInfo2D (Physics2D.RaycastNonAlloc)
        var sc2d = m.GetType("CreativeSpore.SmartColliders.SmartCollider2D");
        var getHit = sc2d.Methods.Single(x => x.Name == "_GetClosestHitInfo2D");
        {
            var b = new MethodBody(getHit);
            var p = b.GetILProcessor();
            p.Emit(OpCodes.Ldarg_0);
            p.Emit(OpCodes.Ldarg_1);
            p.Emit(OpCodes.Ldarg_2);
            p.Emit(OpCodes.Ldarg_3);
            p.Emit(OpCodes.Ldarg, getHit.Parameters[3]);
            p.Emit(OpCodes.Call, OptM("GetClosestHitInfo2D"));
            p.Emit(OpCodes.Ret);
            getHit.Body = b;
        }

        // 3. MummyPlatformCollider::RaycastCameraBounds -> MummyPerfOpt.RaycastCameraBounds
        var mpc = m.GetType("CreativeSpore.SmartColliders.MummyPlatformCollider");
        var rcb = mpc.Methods.Single(x => x.Name == "RaycastCameraBounds");
        {
            var b = new MethodBody(rcb);
            var p = b.GetILProcessor();
            p.Emit(OpCodes.Ldarg_0);
            p.Emit(OpCodes.Ldarg_1);
            p.Emit(OpCodes.Ldarg_2);
            p.Emit(OpCodes.Ldarg_3);
            p.Emit(OpCodes.Ldarg, rcb.Parameters[3]);
            p.Emit(OpCodes.Call, OptM("RaycastCameraBounds"));
            p.Emit(OpCodes.Ret);
            rcb.Body = b;
        }

        // 4. MummyPlatformCollider::GetMovingPlatform -> MummyPerfOpt.GetMovingPlatform
        var gmp = mpc.Methods.Single(x => x.Name == "GetMovingPlatform");
        {
            var b = new MethodBody(gmp);
            var p = b.GetILProcessor();
            p.Emit(OpCodes.Ldarg_0);
            p.Emit(OpCodes.Call, OptM("GetMovingPlatform"));
            p.Emit(OpCodes.Ret);
            gmp.Body = b;
        }

        // 5. MummyPatrolBehaviour: add OnEnable / OnDisable counters + SceneLoader.OnSceneUnloaded hook
        var patrol = m.GetType("MummyPatrolBehaviour");
        Check(!patrol.Methods.Any(x => x.Name == "OnEnable" || x.Name == "OnDisable"), "MummyPatrolBehaviour already has OnEnable/OnDisable");
        var onEn = new MethodDefinition("OnEnable", MethodAttributes.Private | MethodAttributes.HideBySig, m.TypeSystem.Void);
        {
            var p = onEn.Body.GetILProcessor();
            p.Emit(OpCodes.Call, OptM("PatrolOnEnable"));
            p.Emit(OpCodes.Ret);
            patrol.Methods.Add(onEn);
        }
        var onDis = new MethodDefinition("OnDisable", MethodAttributes.Private | MethodAttributes.HideBySig, m.TypeSystem.Void);
        {
            var p = onDis.Body.GetILProcessor();
            p.Emit(OpCodes.Call, OptM("PatrolOnDisable"));
            p.Emit(OpCodes.Ret);
            patrol.Methods.Add(onDis);
        }
        var onUnloaded = m.GetType("SceneLoader").Methods.Single(x => x.Name == "OnSceneUnloaded");
        {
            var p = onUnloaded.Body.GetILProcessor();
            p.InsertBefore(onUnloaded.Body.Instructions[0], p.Create(OpCodes.Call, OptM("OnSceneUnloaded")));
        }
        var onLoaded = m.GetType("SceneLoader").Methods.Single(x => x.Name == "OnSceneLoaded");
        {
            WidenBranches(onLoaded.Body);
            var lastRet = onLoaded.Body.Instructions[onLoaded.Body.Instructions.Count - 1];
            Check(lastRet.OpCode == OpCodes.Ret, "SceneLoader.OnSceneLoaded last op not ret");
            var p = onLoaded.Body.GetILProcessor();
            var callOp = p.Create(OpCodes.Call, OptM("OnSceneLoaded"));
            p.InsertBefore(lastRet, callOp);
            foreach (var ins in onLoaded.Body.Instructions)
                if (ins.Operand == lastRet) ins.Operand = callOp;
        }
        var pgFixed = m.GetType("PlatformerGame").Methods.Single(x => x.Name == "FixedUpdate");
        {
            var p = pgFixed.Body.GetILProcessor();
            p.InsertBefore(pgFixed.Body.Instructions[0], p.Create(OpCodes.Call, OptM("RefreshCameraPos")));
        }

        // 5b. NOP out dead debug-drawing argument-setup blocks in SmartRectCollider2D (eliminates Color.magenta + vSkin.normalized Sqrt per ray!)
        static int NopRange(MethodBody body, int startIdx, int endIdx)
        {
            var ins = body.Instructions;
            var targets = new HashSet<Instruction>();
            foreach (var x in ins)
            {
                if (x.Operand is Instruction t) targets.Add(t);
                else if (x.Operand is Instruction[] arr) foreach (var t2 in arr) if (t2 != null) targets.Add(t2);
            }
            for (int k = startIdx + 1; k <= endIdx; k++)
                Check(!targets.Contains(ins[k]), $"Branch targets inside dead block at idx {k}");
            for (int k = startIdx; k <= endIdx; k++)
            {
                ins[k].OpCode = OpCodes.Nop;
                ins[k].Operand = null;
            }
            return endIdx - startIdx + 1;
        }
        var src2dType = m.GetType("CreativeSpore.SmartColliders.SmartRectCollider2D");
        var solveStatic = src2dType.Methods.Single(x => x.Name == "_DoSolveStaticCollisionSide");
        {
            WidenBranches(solveStatic.Body);
            var ins = solveStatic.Body.Instructions;
            int nNopped = 0;
            // Block 1: right after Ray::.ctor up to NoopDraw3 (Color.magenta + vSkin.normalized)
            int rayCtor = -1, noopCall = -1;
            for (int k = 0; k < ins.Count; k++)
            {
                if (ins[k].Operand is MethodReference mr && mr.DeclaringType.FullName == "UnityEngine.Ray" && mr.Name == ".ctor")
                    rayCtor = k;
                if (rayCtor >= 0 && ins[k].Operand == noop3) { noopCall = k; break; }
            }
            Check(rayCtor >= 0 && noopCall > rayCtor && noopCall - rayCtor < 25, "Unexpected Debug.DrawRay block");
            nNopped += NopRange(solveStatic.Body, rayCtor + 1, noopCall);

            // Blocks 2 & 3: right after IList<bool>::set_Item up to DebugEx::DebugDrawDot
            int dotBlocks = 0;
            for (int k = 0; k < ins.Count; k++)
            {
                if (ins[k].Operand is MethodReference mr && mr.DeclaringType.FullName == "DebugEx" && mr.Name == "DebugDrawDot")
                {
                    int setIdx = -1;
                    for (int j = k - 1; j >= Math.Max(0, k - 30); j--)
                    {
                        if (ins[j].Operand is MethodReference mr2 && mr2.Name == "set_Item") { setIdx = j; break; }
                    }
                    Check(setIdx >= 0, "Could not locate set_Item before DebugDrawDot");
                    nNopped += NopRange(solveStatic.Body, setIdx + 1, k);
                    dotBlocks++;
                }
            }
            Check(dotBlocks == 2, $"Expected 2 DebugDrawDot blocks, got {dotBlocks}");
            Console.WriteLine($"  Stripped {nNopped} dead debug-arg IL instructions from _DoSolveStaticCollisionSide.");
        }
        var solveDyn = src2dType.Methods.Single(x => x.Name == "DoSolveDynamicCollisions");
        {
            WidenBranches(solveDyn.Body);
            var ins = solveDyn.Body.Instructions;
            int rectCall = -1, bgeIdx = -1;
            for (int k = 0; k < ins.Count; k++)
            {
                if (ins[k].Operand is MethodReference mr && mr.DeclaringType.FullName == "DebugEx" && mr.Name == "DebugDrawRect")
                {
                    rectCall = k;
                    for (int j = k - 1; j >= Math.Max(0, k - 40); j--)
                        if (ins[j].OpCode == OpCodes.Bge_Un) { bgeIdx = j; break; }
                    break;
                }
            }
            Check(rectCall > 0 && bgeIdx > 0 && rectCall - bgeIdx < 40, "Unexpected DebugDrawRect block");
            int nNopped = NopRange(solveDyn.Body, bgeIdx + 1, rectCall);
            Console.WriteLine($"  Stripped {nNopped} dead debug-arg IL instructions from DoSolveDynamicCollisions.");
        }

        // 5c. Zero-mask fast-return in _DoSolveDynamicCollisionSide & _DoSolveStaticCollisionSide + strip trailing Debug.DrawRay in _DoSolveDynamicCollisionSide
        var layerMaskToInt = unity.GetType("UnityEngine.LayerMask").Methods.Single(
            x => x.Name == "op_Implicit" && x.ReturnType.FullName == "System.Int32");
        var vec3Zero = unity.GetType("UnityEngine.Vector3").Methods.Single(x => x.Name == "get_zero");

        var solveDynSide = src2dType.Methods.Single(x => x.Name == "_DoSolveDynamicCollisionSide");
        {
            WidenBranches(solveDynSide.Body);
            var ins = solveDynSide.Body.Instructions;
            // Strip trailing Debug.DrawRay(point, normal * 0.1f, Color.green, 0.5f) after loop blt
            int noop4Idx = -1, bltIdx = -1;
            for (int k = 0; k < ins.Count; k++)
            {
                if (ins[k].Operand == noop4)
                {
                    noop4Idx = k;
                    for (int j = k - 1; j >= Math.Max(0, k - 20); j--)
                        if (ins[j].OpCode == OpCodes.Blt) { bltIdx = j; break; }
                    break;
                }
            }
            Check(noop4Idx > 0 && bltIdx > 0 && noop4Idx - bltIdx < 20, "Unexpected Debug.DrawRay block in _DoSolveDynamicCollisionSide");
            int nNopped = NopRange(solveDynSide.Body, bltIdx + 1, noop4Idx);

            var dcpType = src2dType.NestedTypes.Single(t => t.Name == "DynamicCollisionPoint");
            var dcpCtor = dcpType.Methods.Single(x => x.Name == ".ctor");
            var origFirst = solveDynSide.Body.Instructions[0];
            var p = solveDynSide.Body.GetILProcessor();
            p.InsertBefore(origFirst, p.Create(OpCodes.Ldarg, solveDynSide.Parameters[4]));
            p.InsertBefore(origFirst, p.Create(OpCodes.Call, m.ImportReference(layerMaskToInt)));
            p.InsertBefore(origFirst, p.Create(OpCodes.Brtrue, origFirst));
            p.InsertBefore(origFirst, p.Create(OpCodes.Ldc_R4, float.MaxValue));
            p.InsertBefore(origFirst, p.Create(OpCodes.Call, m.ImportReference(vec3Zero)));
            p.InsertBefore(origFirst, p.Create(OpCodes.Newobj, dcpCtor));
            p.InsertBefore(origFirst, p.Create(OpCodes.Ret));
            Console.WriteLine($"  Added zero-mask fast-return + stripped {nNopped} dead debug IL ops from _DoSolveDynamicCollisionSide.");
        }
        {
            WidenBranches(solveStatic.Body);
            var origFirst = solveStatic.Body.Instructions[0];
            var p = solveStatic.Body.GetILProcessor();
            p.InsertBefore(origFirst, p.Create(OpCodes.Ldarg, solveStatic.Parameters[4]));
            p.InsertBefore(origFirst, p.Create(OpCodes.Call, m.ImportReference(layerMaskToInt)));
            p.InsertBefore(origFirst, p.Create(OpCodes.Brtrue, origFirst));
            p.InsertBefore(origFirst, p.Create(OpCodes.Ldarg_2));
            p.InsertBefore(origFirst, p.Create(OpCodes.Call, OptM("ClearContacts")));
            p.InsertBefore(origFirst, p.Create(OpCodes.Call, m.ImportReference(vec3Zero)));
            p.InsertBefore(origFirst, p.Create(OpCodes.Ret));
            Console.WriteLine("  Added zero-mask fast-return to _DoSolveStaticCollisionSide.");
        }

        // 6. Spider::FixedUpdate: skip far-offscreen wall-crawling spiders (state == 6 && >18x13 from cam)
        var spider = m.GetType("Spider");
        var entityStateField = m.GetType("Entity").Fields.Single(f => f.Name == "currentState");
        var spFix = spider.Methods.Single(x => x.Name == "FixedUpdate");
        {
            WidenBranches(spFix.Body);
            var origFirst = spFix.Body.Instructions[0];
            var p = spFix.Body.GetILProcessor();
            p.InsertBefore(origFirst, p.Create(OpCodes.Ldarg_0));
            p.InsertBefore(origFirst, p.Create(OpCodes.Ldfld, entityStateField));
            p.InsertBefore(origFirst, p.Create(OpCodes.Ldc_I4_6));
            p.InsertBefore(origFirst, p.Create(OpCodes.Bne_Un, origFirst));
            p.InsertBefore(origFirst, p.Create(OpCodes.Ldarg_0));
            p.InsertBefore(origFirst, p.Create(OpCodes.Ldc_R4, 18f));
            p.InsertBefore(origFirst, p.Create(OpCodes.Ldc_R4, 13f));
            p.InsertBefore(origFirst, p.Create(OpCodes.Call, OptM("IsFarOffScreen")));
            p.InsertBefore(origFirst, p.Create(OpCodes.Brfalse, origFirst));
            p.InsertBefore(origFirst, p.Create(OpCodes.Ret));
        }

        // 7. SmartRectCollider2D::FixedUpdate: skip stationary far-offscreen colliders
        var src2d = m.GetType("CreativeSpore.SmartColliders.SmartRectCollider2D");
        var prevPosField = sc2d.Fields.Single(f => f.Name == "m_prevPos");
        var movPlatsField = sc2d.Fields.Single(f => f.Name == "m_movingPlatforms");
        var getCount = movPlatsField.FieldType.Resolve().Methods.Single(x => x.Name == "get_Count");
        var getCountInst = new MethodReference("get_Count", m.TypeSystem.Int32, movPlatsField.FieldType) { HasThis = true };
        var srcFix = src2d.Methods.Single(x => x.Name == "FixedUpdate");
        {
            WidenBranches(srcFix.Body);
            var origFirst = srcFix.Body.Instructions[0];
            var p = srcFix.Body.GetILProcessor();
            p.InsertBefore(origFirst, p.Create(OpCodes.Ldarg_0));
            p.InsertBefore(origFirst, p.Create(OpCodes.Ldarg_0));
            p.InsertBefore(origFirst, p.Create(OpCodes.Ldfld, prevPosField));
            p.InsertBefore(origFirst, p.Create(OpCodes.Ldarg_0));
            p.InsertBefore(origFirst, p.Create(OpCodes.Ldfld, movPlatsField));
            p.InsertBefore(origFirst, p.Create(OpCodes.Callvirt, m.ImportReference(getCountInst)));
            p.InsertBefore(origFirst, p.Create(OpCodes.Call, OptM("CanSkipOffscreenCollider")));
            p.InsertBefore(origFirst, p.Create(OpCodes.Brfalse, origFirst));
            p.InsertBefore(origFirst, p.Create(OpCodes.Ret));
        }

        // 8. TilemapChunk::OnWillRenderObject: apply PixelSnap material once per enable instead of every camera/frame
        var tmc = m.GetType("CreativeSpore.SuperTilemapEditor.TilemapChunk");
        var matDoneField = new FieldDefinition("m_optMatSet", FieldAttributes.Private, m.TypeSystem.Boolean);
        tmc.Fields.Add(matDoneField);
        var tmcEnable = tmc.Methods.Single(x => x.Name == "OnEnable");
        {
            var p = tmcEnable.Body.GetILProcessor();
            var f0 = tmcEnable.Body.Instructions[0];
            p.InsertBefore(f0, p.Create(OpCodes.Ldarg_0));
            p.InsertBefore(f0, p.Create(OpCodes.Ldc_I4_0));
            p.InsertBefore(f0, p.Create(OpCodes.Stfld, matDoneField));
        }
        var tmcWill = tmc.Methods.Single(x => x.Name == "OnWillRenderObject");
        {
            WidenBranches(tmcWill.Body);
            var f0 = tmcWill.Body.Instructions[0];
            var p = tmcWill.Body.GetILProcessor();
            p.InsertBefore(f0, p.Create(OpCodes.Ldarg_0));
            p.InsertBefore(f0, p.Create(OpCodes.Ldfld, matDoneField));
            p.InsertBefore(f0, p.Create(OpCodes.Brfalse, f0));
            p.InsertBefore(f0, p.Create(OpCodes.Ret));
            // Set m_optMatSet = true right before the final ret (not the early Tileset==null ret)
            var lastRet = tmcWill.Body.Instructions[tmcWill.Body.Instructions.Count - 1];
            Check(lastRet.OpCode == OpCodes.Ret, "TilemapChunk.OnWillRenderObject last op not ret");
            var setTrue0 = p.Create(OpCodes.Ldarg_0);
            p.InsertBefore(lastRet, setTrue0);
            p.InsertBefore(lastRet, p.Create(OpCodes.Ldc_I4_1));
            p.InsertBefore(lastRet, p.Create(OpCodes.Stfld, matDoneField));
            // Redirect any branch that pointed to lastRet to setTrue0
            foreach (var ins in tmcWill.Body.Instructions)
                if (ins.Operand == lastRet) ins.Operand = setTrue0;
        }
        Console.WriteLine("  Applied MummyPerfOpt R1 patches (RaycastNonAlloc, RaycastCameraBounds, GetMovingPlatform cache, Spider/Collider offscreen cull, TilemapChunk one-shot, maxDeltaTime=0.05).");
    }

    public static void Main(string[] args)
    {
        Directory.CreateDirectory(args[1]);
        string helperDll = args.Length >= 3 ? args[2] : null;
        using var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(args[0]);
        var options = new ReaderParameters { AssemblyResolver = resolver };
        using var unity = ModuleDefinition.ReadModule(Path.Combine(args[0], "UnityEngine.dll"), options);
        foreach (bool first in new[]{true, false})
        {
            string file = first ? "Assembly-CSharp-firstpass.dll" : "Assembly-CSharp.dll";
            string input = Path.Combine(args[0], file), output = Path.Combine(args[1], file);
            Check(Path.GetFullPath(input) != Path.GetFullPath(output), "Keep the base assemblies intact");
            var pin = first ? "c3be97562ed5c68a387eea6d03c844925a1eb73d652b15b561406c4116f0da7c" :
                "6d37595336581e208ec31453e7a307e6fc78bc47d32d93e157605ba9320f204a";
            Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(input))).ToLowerInvariant() == pin, file);
            using var m = ModuleDefinition.ReadModule(input, options);
            int count = m.GetTypes().SelectMany(t => t.Methods).Count(x => x.HasBody);
            Optimize(m, unity, first, first ? null : helperDll);
            m.Write(output, new WriterParameters { Timestamp = 0 });
            using var after = ModuleDefinition.ReadModule(output, options);
            Check(!after.AssemblyReferences.Any(r => r.Name == "Assembly-CSharp" || r.Name == "MummyPerfOpt"),
                  "Dangling AssemblyReference in " + file);
            var methods = after.GetTypes().SelectMany(t => t.Methods).Where(x => x.HasBody).ToList();
            Check(methods.Count(x => x.Name == "InactiveImagePass") == (first ? effects.Length : 1), file);
            foreach (var method in methods)
            {
                var code = method.Body.Instructions.ToHashSet();
                Check(code.Count > 0, method.FullName);
                foreach (var i in code)
                {
                    if (i.Operand is Instruction dest) Check(code.Contains(dest), method.FullName);
                    if (i.Operand is Instruction[] jumps) Check(jumps.All(j => j != null && code.Contains(j)), method.FullName);
                    if (i.Operand is MethodReference target && target.Name == "OnRenderImage" &&
                        (target.DeclaringType.FullName == camera || effects.Contains(target.DeclaringType.Name)))
                        throw new InvalidDataException(target.FullName);
                }
            }
            if (!first)
            {
                var ops = after.GetType("Startup").Methods.Single(x => x.Name == "Init").Body.Instructions;
                for (int j = 0; j < settings.Length; j++)
                    Check(ops[j * 2].OpCode == OpCodes.Ldc_I4_0 && ((MethodReference)ops[j * 2 + 1].Operand).Resolve().Name == settings[j], settings[j]);
            }
            Console.WriteLine($"{file}  {methods.Count} method bodies verified (BAD=0). {new FileInfo(output).Length} bytes.");
        }
    }
}
