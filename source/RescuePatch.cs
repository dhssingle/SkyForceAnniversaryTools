using Mono.Cecil;
using Mono.Cecil.Cil;

internal static partial class RescuePatch
{
    internal const int DefaultCount = 5;
    internal const int MinCount = 1;
    internal const int MaxCount = 20;
    internal const int DefaultChance = -1;
    internal const int LastCampaignStage = 9;
    private const string LocalPilotId = "party-animal-local-pilot";
    private const float FirstTargetZ = 10f;
    private const float TargetSpacing = 5f;
    private const float TargetSideOffset = 1.9f;

    internal static byte[] Create(string original)
    {
        using var module = ModuleDefinition.ReadModule(original, new ReaderParameters { InMemory = true });
        TypeDefinition manager = module.GetType("WrecksManager");
        TypeDefinition friend = module.GetType("FriendWreck");
        TypeDefinition wreck = manager.NestedTypes.Single(type => type.Name == "Wreck");
        MethodDefinition normalSpawn = Method(manager, "CreateWrecksForSubStage");
        MethodDefinition collection = Method(friend, "OnCollected");

        var spawnTargets = new MethodDefinition("SpawnPartyAnimalLocalTargets", MethodAttributes.Assembly | MethodAttributes.Static, module.TypeSystem.Void);
        manager.Methods.Add(spawnTargets);
        EmitSpawnTargets(module, spawnTargets, manager, friend, wreck, normalSpawn, collection);

        var stageStart = Method(module.GetType("Stage"), "EvStartGame");
        var atStart = stageStart.Body.GetILProcessor();
        atStart.InsertBefore(stageStart.Body.Instructions[0], atStart.Create(OpCodes.Call, spawnTargets));

        // Local targets omit the online notification, star reward and remote wreck pickup key.
        // The game's original collection event, effects and statistics run below this branch.
        var atCollection = collection.Body.GetILProcessor();
        Instruction pickupKey = collection.Body.Instructions.Single(instruction => Equals(instruction.Operand, "WreckPickup_"));
        FieldDefinition collectionEventField = Field(friend, "EventCollected");
        Instruction collectionEvent = collection.Body.Instructions.First(instruction => instruction.Operand == collectionEventField);
        MethodReference stringEquals = CallIn(normalSpawn, "System.String", "op_Equality");
        atCollection.InsertBefore(pickupKey, atCollection.Create(OpCodes.Ldarg_0));
        atCollection.InsertBefore(pickupKey, atCollection.Create(OpCodes.Ldfld, Field(friend, "wreck")));
        atCollection.InsertBefore(pickupKey, atCollection.Create(OpCodes.Ldfld, Field(wreck, "ID")));
        atCollection.InsertBefore(pickupKey, atCollection.Create(OpCodes.Ldstr, LocalPilotId));
        atCollection.InsertBefore(pickupKey, atCollection.Create(OpCodes.Call, stringEquals));
        atCollection.InsertBefore(pickupKey, atCollection.Create(OpCodes.Brtrue, collectionEvent));

        ApplyProbabilitySettings(module, manager, stageStart);
        ApplyCombatSettings(module, manager, stageStart);

        using var image = new MemoryStream();
        module.Write(image, new WriterParameters { Timestamp = 0 });
        return image.ToArray();
    }

    private static void EmitSpawnTargets(ModuleDefinition module, MethodDefinition spawn, TypeDefinition manager,
        TypeDefinition friend, TypeDefinition wreck, MethodDefinition normalSpawn, MethodDefinition collection)
    {
        MethodReference instantiate = CallIn(normalSpawn, "UnityEngine.Object", "Instantiate");
        MethodReference objectExists = CallIn(collection, "UnityEngine.Object", "op_Inequality");
        MethodReference getComponent = CallIn(normalSpawn, "UnityEngine.GameObject", "GetComponent");
        MethodReference getTransform = CallIn(normalSpawn, "UnityEngine.GameObject", "get_transform");
        MethodReference setPosition = CallIn(normalSpawn, "UnityEngine.Transform", "set_position");
        TypeReference vector = setPosition.Parameters[0].ParameterType;
        var vectorConstructor = new MethodReference(".ctor", module.TypeSystem.Void, vector) { HasThis = true };
        for (int axis = 0; axis < 3; axis++)
            vectorConstructor.Parameters.Add(new ParameterDefinition(module.TypeSystem.Single));
        TypeDefinition settings = module.GetType("GameSettings");
        FieldDefinition managerSingleton = Field(manager, "singleton");
        FieldDefinition prefab = Field(manager, "WreckPrefab");
        MethodReference debugLog = CallIn(Method(manager, "SendWreck"), "UnityEngine.MonoBehaviour", "print");
        MethodDefinition readCount = AddSettingsReader(module, manager, "ReadPartyAnimalPilotCount",
            IniConfiguration.PilotCount, DefaultCount, MinCount, MaxCount);
        var concat = new MethodReference("Concat", module.TypeSystem.String, module.TypeSystem.String);
        concat.Parameters.Add(new ParameterDefinition(module.TypeSystem.Object));
        concat.Parameters.Add(new ParameterDefinition(module.TypeSystem.Object));

        var target = new VariableDefinition(prefab.FieldType);
        var pilot = new VariableDefinition(wreck);
        var count = new VariableDefinition(module.TypeSystem.Int32);
        var index = new VariableDefinition(module.TypeSystem.Int32);
        spawn.Body.Variables.Add(target);
        spawn.Body.Variables.Add(pilot);
        spawn.Body.Variables.Add(count);
        spawn.Body.Variables.Add(index);
        spawn.Body.InitLocals = true;

        ILProcessor il = spawn.Body.GetILProcessor();
        Instruction end = il.Create(OpCodes.Ret);
        il.Emit(OpCodes.Call, Method(settings, "get_IsSelectedNormalStage"));
        il.Emit(OpCodes.Brfalse, end);
        il.Emit(OpCodes.Call, Method(settings, "get_SelectedStage"));
        il.Emit(OpCodes.Ldc_I4_1);
        il.Emit(OpCodes.Bne_Un, end);

        il.Emit(OpCodes.Ldsfld, managerSingleton);
        il.Emit(OpCodes.Ldnull);
        il.Emit(OpCodes.Call, objectExists);
        il.Emit(OpCodes.Brfalse, end);
        il.Emit(OpCodes.Ldsfld, managerSingleton);
        il.Emit(OpCodes.Ldfld, prefab);
        il.Emit(OpCodes.Ldnull);
        il.Emit(OpCodes.Call, objectExists);
        il.Emit(OpCodes.Brfalse, end);
        il.Emit(OpCodes.Call, readCount);
        il.Emit(OpCodes.Stloc, count);

        Instruction nextPilot = il.Create(OpCodes.Ldsfld, managerSingleton);
        il.Append(nextPilot);
        il.Emit(OpCodes.Ldfld, prefab);
        il.Emit(OpCodes.Call, instantiate);
        il.Emit(OpCodes.Castclass, prefab.FieldType);
        il.Emit(OpCodes.Stloc, target);

        // Alternate sides and space the pilots along Stage 1's world Z axis.
        il.Emit(OpCodes.Ldloc, target);
        il.Emit(OpCodes.Callvirt, getTransform);
        il.Emit(OpCodes.Ldc_R4, -TargetSideOffset);
        il.Emit(OpCodes.Ldloc, index);
        il.Emit(OpCodes.Ldc_I4_1);
        il.Emit(OpCodes.And);
        il.Emit(OpCodes.Conv_R4);
        il.Emit(OpCodes.Ldc_R4, 2f * TargetSideOffset);
        il.Emit(OpCodes.Mul);
        il.Emit(OpCodes.Add);
        il.Emit(OpCodes.Ldc_R4, 0f);
        il.Emit(OpCodes.Ldc_R4, FirstTargetZ);
        il.Emit(OpCodes.Ldloc, index);
        il.Emit(OpCodes.Conv_R4);
        il.Emit(OpCodes.Ldc_R4, TargetSpacing);
        il.Emit(OpCodes.Mul);
        il.Emit(OpCodes.Add);
        il.Emit(OpCodes.Newobj, vectorConstructor);
        il.Emit(OpCodes.Callvirt, setPosition);

        il.Emit(OpCodes.Newobj, Method(wreck, ".ctor"));
        il.Emit(OpCodes.Stloc, pilot);
        il.Emit(OpCodes.Ldloc, pilot);
        il.Emit(OpCodes.Ldstr, LocalPilotId);
        il.Emit(OpCodes.Stfld, Field(wreck, "ID"));
        il.Emit(OpCodes.Ldloc, target);
        il.Emit(OpCodes.Callvirt, getComponent);
        il.Emit(OpCodes.Dup);
        il.Emit(OpCodes.Ldloc, pilot);
        il.Emit(OpCodes.Stfld, Field(friend, "wreck"));

        il.Emit(OpCodes.Ldstr, "LOCAL PILOT ");
        il.Emit(OpCodes.Ldloc, index);
        il.Emit(OpCodes.Ldc_I4_1);
        il.Emit(OpCodes.Add);
        il.Emit(OpCodes.Dup);
        il.Emit(OpCodes.Stloc, index);
        il.Emit(OpCodes.Box, module.TypeSystem.Int32);
        il.Emit(OpCodes.Call, concat);
        il.Emit(OpCodes.Callvirt, Method(friend, "SetLabel"));

        il.Emit(OpCodes.Ldloc, index);
        il.Emit(OpCodes.Ldloc, count);
        il.Emit(OpCodes.Blt, nextPilot);

        il.Emit(OpCodes.Ldstr, "[SkyForceAnniversaryTools] Stage 1 local rescue targets: ");
        il.Emit(OpCodes.Ldloc, count);
        il.Emit(OpCodes.Box, module.TypeSystem.Int32);
        il.Emit(OpCodes.Call, concat);
        il.Emit(OpCodes.Call, debugLog);
        il.Append(end);
    }

    private static MethodDefinition AddSettingsReader(ModuleDefinition module, TypeDefinition owner, string name,
        string key, int fallback, int minimum, int maximum)
    {
        var reader = new MethodDefinition(name, MethodAttributes.Private | MethodAttributes.Static, module.TypeSystem.Int32);
        owner.Methods.Add(reader);

        MethodReference dataPath = CallIn(Method(module.GetType("FPS"), "GetMasterPath"), "UnityEngine.Application", "get_dataPath");
        MethodDefinition loadSetup = Method(module.GetType("GameInputConfigManager"), "LoadSetup");
        MethodReference readText = CallIn(loadSetup, "System.IO.File", "ReadAllText");
        MethodReference concat = CallIn(Method(module.GetType("FriendWreck"), "OnCollected"), "System.String", "Concat");
        MethodReference tryParse = CallIn(Method(module.GetType("WrecksManager"), "onWrecksReceived"), "System.Int32", "TryParse");

        // Unity 4 uses the .NET Framework layout, where these regex types are in System.dll.
        AssemblyNameReference? system = module.AssemblyReferences.SingleOrDefault(reference => reference.Name == "System");
        if (system is null)
        {
            system = AssemblyNameReference.Parse("System, Version=2.0.5.0, Culture=neutral, PublicKeyToken=7cec85d7bea7798e");
            module.AssemblyReferences.Add(system);
        }
        const string regexNamespace = "System.Text.RegularExpressions";
        var regexType = new TypeReference(regexNamespace, "Regex", module, system);
        var regexOptions = new TypeReference(regexNamespace, "RegexOptions", module, system, valueType: true);
        var matchType = new TypeReference(regexNamespace, "Match", module, system);
        var collectionType = new TypeReference(regexNamespace, "GroupCollection", module, system);
        var groupType = new TypeReference(regexNamespace, "Group", module, system);
        var captureType = new TypeReference(regexNamespace, "Capture", module, system);
        var match = new MethodReference("Match", matchType, regexType);
        match.Parameters.Add(new ParameterDefinition(module.TypeSystem.String));
        match.Parameters.Add(new ParameterDefinition(module.TypeSystem.String));
        match.Parameters.Add(new ParameterDefinition(regexOptions));
        var getGroups = new MethodReference("get_Groups", collectionType, matchType) { HasThis = true };
        var getGroup = new MethodReference("get_Item", groupType, collectionType) { HasThis = true };
        getGroup.Parameters.Add(new ParameterDefinition(module.TypeSystem.Int32));
        var getValue = new MethodReference("get_Value", module.TypeSystem.String, captureType) { HasThis = true };

        var value = new VariableDefinition(module.TypeSystem.Int32);
        var parsed = new VariableDefinition(module.TypeSystem.Int32);
        reader.Body.Variables.Add(value);
        reader.Body.Variables.Add(parsed);
        reader.Body.InitLocals = true;

        ILProcessor il = reader.Body.GetILProcessor();
        Instruction tryStart = il.Create(OpCodes.Call, dataPath);
        Instruction catchStart = il.Create(OpCodes.Pop);
        Instruction loadValue = il.Create(OpCodes.Ldloc, value);
        Instruction leaveTry = il.Create(OpCodes.Leave, loadValue);
        il.Emit(OpCodes.Ldc_I4, fallback);
        il.Emit(OpCodes.Stloc, value);
        il.Append(tryStart);
        il.Emit(OpCodes.Ldstr, "/" + IniConfiguration.RelativePath);
        il.Emit(OpCodes.Call, concat);
        il.Emit(OpCodes.Call, readText);
        il.Emit(OpCodes.Ldstr, IniConfiguration.ValuePattern(key));
        il.Emit(OpCodes.Ldc_I4, (int)IniConfiguration.MatchOptions);
        il.Emit(OpCodes.Call, match);
        il.Emit(OpCodes.Callvirt, getGroups);
        il.Emit(OpCodes.Ldc_I4_1);
        il.Emit(OpCodes.Callvirt, getGroup);
        il.Emit(OpCodes.Callvirt, getValue);
        il.Emit(OpCodes.Ldloca, parsed);
        il.Emit(OpCodes.Call, tryParse);
        il.Emit(OpCodes.Brfalse, leaveTry);
        il.Emit(OpCodes.Ldloc, parsed);
        il.Emit(OpCodes.Ldc_I4, minimum);
        il.Emit(OpCodes.Blt, leaveTry);
        il.Emit(OpCodes.Ldloc, parsed);
        il.Emit(OpCodes.Ldc_I4, maximum);
        il.Emit(OpCodes.Bgt, leaveTry);
        il.Emit(OpCodes.Ldloc, parsed);
        il.Emit(OpCodes.Stloc, value);
        il.Append(leaveTry);
        il.Append(catchStart);
        il.Emit(OpCodes.Leave, loadValue);
        il.Append(loadValue);
        il.Emit(OpCodes.Ret);

        reader.Body.ExceptionHandlers.Add(new ExceptionHandler(ExceptionHandlerType.Catch)
        {
            CatchType = loadSetup.Body.ExceptionHandlers.Single(handler => handler.HandlerType == ExceptionHandlerType.Catch).CatchType,
            TryStart = tryStart,
            TryEnd = catchStart,
            HandlerStart = catchStart,
            HandlerEnd = loadValue,
        });
        return reader;
    }

    private static MethodDefinition Method(TypeDefinition owner, string name) =>
        owner.Methods.Single(method => method.Name == name);

    private static FieldDefinition Field(TypeDefinition owner, string name) =>
        owner.Fields.Single(field => field.Name == name);

    private static MethodReference CallIn(MethodDefinition caller, string owner, string name) =>
        caller.Body.Instructions.Select(instruction => instruction.Operand).OfType<MethodReference>()
            .First(method => method.DeclaringType.FullName == owner && method.Name == name);
}
