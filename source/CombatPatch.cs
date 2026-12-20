using Mono.Cecil;
using Mono.Cecil.Cil;

internal static partial class RescuePatch
{
    internal const int DefaultAttackPowerPercent = 100;
    internal const int MinAttackPowerPercent = 10;
    internal const int MaxAttackPowerPercent = 100000;
    internal const int DefaultAttackSpeedPercent = 100;
    internal const int MinAttackSpeedPercent = 10;
    internal const int MaxAttackSpeedPercent = 1000;

    // Scales damage and the auto-fire cadence of every player weapon by percentages read
    // from the tool's INI. Values are cached per stage, so they are read at stage start.
    private static void ApplyCombatSettings(ModuleDefinition module, TypeDefinition manager, MethodDefinition stageStart)
    {
        TypeDefinition weaponPlayer = module.GetType("WeaponPlayer");

        var powerField = new FieldDefinition("PartyAnimalAttackPowerPercent",
            FieldAttributes.Private | FieldAttributes.Static, module.TypeSystem.Int32);
        var speedField = new FieldDefinition("PartyAnimalAttackSpeedPercent",
            FieldAttributes.Private | FieldAttributes.Static, module.TypeSystem.Int32);
        weaponPlayer.Fields.Add(powerField);
        weaponPlayer.Fields.Add(speedField);

        MethodDefinition readPower = AddSettingsReader(module, weaponPlayer, "ReadPartyAnimalAttackPower",
            IniConfiguration.AttackPower, DefaultAttackPowerPercent, MinAttackPowerPercent, MaxAttackPowerPercent);
        MethodDefinition readSpeed = AddSettingsReader(module, weaponPlayer, "ReadPartyAnimalAttackSpeed",
            IniConfiguration.AttackSpeed, DefaultAttackSpeedPercent, MinAttackSpeedPercent, MaxAttackSpeedPercent);

        var refresh = new MethodDefinition("RefreshPartyAnimalCombatSettings",
            MethodAttributes.Assembly | MethodAttributes.Static, module.TypeSystem.Void);
        weaponPlayer.Methods.Add(refresh);

        MethodReference debugLog = CallIn(Method(manager, "SendWreck"), "UnityEngine.MonoBehaviour", "print");
        var concat = new MethodReference("Concat", module.TypeSystem.String, module.TypeSystem.String);
        concat.Parameters.Add(new ParameterDefinition(module.TypeSystem.Object));
        concat.Parameters.Add(new ParameterDefinition(module.TypeSystem.Object));

        ILProcessor refreshIl = refresh.Body.GetILProcessor();
        refreshIl.Emit(OpCodes.Call, readPower);
        refreshIl.Emit(OpCodes.Stsfld, powerField);
        refreshIl.Emit(OpCodes.Call, readSpeed);
        refreshIl.Emit(OpCodes.Stsfld, speedField);

        refreshIl.Emit(OpCodes.Ldstr, "[SkyForceAnniversaryTools] Attack power percent: ");
        refreshIl.Emit(OpCodes.Ldsfld, powerField);
        refreshIl.Emit(OpCodes.Box, module.TypeSystem.Int32);
        refreshIl.Emit(OpCodes.Call, concat);
        refreshIl.Emit(OpCodes.Call, debugLog);

        refreshIl.Emit(OpCodes.Ldstr, "[SkyForceAnniversaryTools] Attack speed percent: ");
        refreshIl.Emit(OpCodes.Ldsfld, speedField);
        refreshIl.Emit(OpCodes.Box, module.TypeSystem.Int32);
        refreshIl.Emit(OpCodes.Call, concat);
        refreshIl.Emit(OpCodes.Call, debugLog);
        refreshIl.Emit(OpCodes.Ret);

        MethodDefinition getPower = AddPercentMultiplier(module, weaponPlayer,
            "GetPartyAnimalAttackPowerMultiplier", powerField, refresh);
        MethodDefinition getSpeed = AddPercentMultiplier(module, weaponPlayer,
            "GetPartyAnimalAttackSpeedMultiplier", speedField, refresh);

        ILProcessor atStart = stageStart.Body.GetILProcessor();
        atStart.InsertBefore(stageStart.Body.Instructions[0], atStart.Create(OpCodes.Call, refresh));

        // Bullets created by WeaponPlayer subclasses (SingleShot, DoubleShot, TripleShot,
        // Flamethrower, Missile, wingmen) use GetBulletDamage.
        MethodDefinition getBulletDamage = Method(weaponPlayer, "GetBulletDamage");
        Instruction damageReturn = getBulletDamage.Body.Instructions.Last(instruction => instruction.OpCode == OpCodes.Ret);
        VerifyWeaponDamageLoad(damageReturn.Previous, "WeaponPlayer.GetBulletDamage");
        ILProcessor damageIl = getBulletDamage.Body.GetILProcessor();
        damageIl.InsertBefore(damageReturn, damageIl.Create(OpCodes.Call, getPower));
        damageIl.InsertBefore(damageReturn, damageIl.Create(OpCodes.Mul));

        // The Laser assigns its damage directly to a BulletLaser and the MegaBomb assigns
        // its damage directly to a BulletWave. Both bypass WeaponPlayer.GetBulletDamage.
        MultiplyBulletDamageAssignment(module, module.GetType("Weapon_Laser"), "InstantiateLaser", getPower);
        MultiplyBulletDamageAssignment(module, module.GetType("Weapon_MegaBomb"), "EvBtnMegaBombPressed", getPower);

        // WeaponPlayer.LateUpdate is the auto-fire timer used by SingleShot, DoubleShot,
        // TripleShot, Flamethrower, Missile and wingmen. Accumulating deltaTime faster
        // shortens the interval without changing the displayed upgrade values.
        MethodDefinition lateUpdate = Method(weaponPlayer, "LateUpdate");
        Instruction deltaTime = lateUpdate.Body.Instructions.Single(instruction =>
            instruction.OpCode == OpCodes.Call &&
            instruction.Operand is MethodReference called &&
            called.DeclaringType.FullName == "UnityEngine.Time" && called.Name == "get_deltaTime");
        ILProcessor cadenceIl = lateUpdate.Body.GetILProcessor();
        Instruction scaleDelta = cadenceIl.Create(OpCodes.Call, getSpeed);
        Instruction multiplyDelta = cadenceIl.Create(OpCodes.Mul);
        cadenceIl.InsertAfter(deltaTime, multiplyDelta);
        cadenceIl.InsertAfter(deltaTime, scaleDelta);
    }

    private static MethodDefinition AddPercentMultiplier(ModuleDefinition module, TypeDefinition owner, string name,
        FieldDefinition percentField, MethodDefinition refresh)
    {
        var multiplier = new MethodDefinition(name, MethodAttributes.Assembly | MethodAttributes.Static, module.TypeSystem.Single);
        owner.Methods.Add(multiplier);
        ILProcessor il = multiplier.Body.GetILProcessor();
        Instruction loadCached = il.Create(OpCodes.Ldsfld, percentField);
        il.Emit(OpCodes.Ldsfld, percentField);
        il.Emit(OpCodes.Ldc_I4_0);
        il.Emit(OpCodes.Bgt, loadCached);
        il.Emit(OpCodes.Call, refresh);
        il.Append(loadCached);
        il.Emit(OpCodes.Conv_R4);
        il.Emit(OpCodes.Ldc_R4, 100f);
        il.Emit(OpCodes.Div);
        il.Emit(OpCodes.Ret);
        return multiplier;
    }

    private static void VerifyWeaponDamageLoad(Instruction? loadDamage, string where)
    {
        if (loadDamage is null || loadDamage.OpCode != OpCodes.Ldfld || loadDamage.Operand is not FieldReference field ||
            field.Name != "_Damage" || field.DeclaringType.FullName != "WeaponPlayer/WeaponLevel")
            throw new InvalidOperationException("Unexpected game code (weapon damage load) in " + where + ".");
    }

    private static void MultiplyBulletDamageAssignment(ModuleDefinition module, TypeDefinition owner, string methodName,
        MethodReference multiplier)
    {
        MethodDefinition method = Method(owner, methodName);
        Instruction assignment = method.Body.Instructions.Single(instruction =>
            (instruction.OpCode == OpCodes.Callvirt || instruction.OpCode == OpCodes.Call) &&
            instruction.Operand is MethodReference called && called.DeclaringType.FullName == "Bullet" &&
            called.Name == "set_Damage");
        Instruction loadDamage = assignment.Previous;
        VerifyWeaponDamageLoad(loadDamage, owner.FullName + "." + methodName);
        ILProcessor il = method.Body.GetILProcessor();
        Instruction scaleDamage = il.Create(OpCodes.Call, multiplier);
        il.InsertAfter(loadDamage, scaleDamage);
        il.InsertAfter(scaleDamage, il.Create(OpCodes.Mul));
    }
}
