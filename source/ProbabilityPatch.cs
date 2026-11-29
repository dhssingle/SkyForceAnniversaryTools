using Mono.Cecil;
using Mono.Cecil.Cil;

internal static partial class RescuePatch
{
    private static void ApplyProbabilitySettings(ModuleDefinition module, TypeDefinition manager, MethodDefinition stageStart)
    {
        MethodDefinition resolveChance = AddChanceResolver(module, manager);
        TypeDefinition promotions = module.GetType("Promocje");
        MethodDefinition readVip = AddSettingsReader(module, promotions, "ReadPartyAnimalVipChance", IniConfiguration.VipChance, DefaultChance, 0, 100);
        MethodDefinition rollVip = Method(promotions, "Set");
        ILProcessor vip = rollVip.Body.GetILProcessor();
        Instruction originalVip = LoadFieldIn(rollVip, Field(promotions, "_RandForVip"));
        Instruction readVipSetting = vip.Create(OpCodes.Call, readVip);
        vip.InsertAfter(originalVip, readVipSetting);
        vip.InsertAfter(readVipSetting, vip.Create(OpCodes.Call, resolveChance));
        ApplyVipTargetStage(module, promotions);

        TypeDefinition cards = module.GetType("CardsManager");
        // Zero represents the game default before the first stage loads.
        var cardChance = new FieldDefinition("PartyAnimalCardChancePlusOne", FieldAttributes.Assembly | FieldAttributes.Static, module.TypeSystem.Int32);
        cards.Fields.Add(cardChance);
        MethodDefinition readCard = AddSettingsReader(module, cards, "ReadPartyAnimalCardChance", IniConfiguration.CardChance, DefaultChance, 0, 100);
        MethodDefinition readCardStage = AddSettingsReader(module, cards, "ReadPartyAnimalCardStage", IniConfiguration.CardStage, 0, 1, LastCampaignStage);
        MethodReference log = CallIn(Method(manager, "SendWreck"), "UnityEngine.MonoBehaviour", "print");
        MethodDefinition refreshCard = AddCardChanceRefresh(module, cards, cardChance, readCard, readCardStage, log);
        ILProcessor stage = stageStart.Body.GetILProcessor();
        stage.InsertBefore(stageStart.Body.Instructions[0], stage.Create(OpCodes.Call, refreshCard));

        TypeDefinition box = module.GetType("EnemyBox");
        MethodDefinition rollBox = Method(box, "onDestroyed");
        ILProcessor atBox = rollBox.Body.GetILProcessor();
        Instruction originalBox = LoadFieldIn(rollBox, Field(box, "_CardProbability"));
        Instruction loadCardSetting = atBox.Create(OpCodes.Ldsfld, cardChance);
        Instruction one = atBox.Create(OpCodes.Ldc_I4_1);
        Instruction percentage = atBox.Create(OpCodes.Sub);
        atBox.InsertAfter(originalBox, loadCardSetting);
        atBox.InsertAfter(loadCardSetting, one);
        atBox.InsertAfter(one, percentage);
        atBox.InsertAfter(percentage, atBox.Create(OpCodes.Call, resolveChance));
        Instruction createCard = rollBox.Body.Instructions.Single(instruction =>
            instruction.Operand is MethodReference method && method.Name == "CreateRandomCard");
        Instruction markCardDrop = createCard.Next.Next;
        atBox.InsertBefore(markCardDrop, atBox.Create(OpCodes.Ldsfld, cardChance));
        atBox.InsertBefore(markCardDrop, atBox.Create(OpCodes.Brfalse, markCardDrop));
        atBox.InsertBefore(markCardDrop, atBox.Create(OpCodes.Ldstr, "[SkyForceAnniversaryTools] Card drop created."));
        atBox.InsertBefore(markCardDrop, atBox.Create(OpCodes.Call, log));

        MethodDefinition pickCard = Method(cards, "GetRandomCard");
        MethodDefinition scaleRoll = AddCardRollScaler(module, cards, cardChance, pickCard);
        ILProcessor atSelection = pickCard.Body.GetILProcessor();
        Instruction random = pickCard.Body.Instructions.Single(instruction => instruction.Operand is MethodReference method &&
            method.DeclaringType.FullName == "UnityEngine.Random" && method.Name == "get_value");
        Instruction self = atSelection.Create(OpCodes.Ldarg_0);
        Instruction difficulty = atSelection.Create(OpCodes.Ldarg_1);
        atSelection.InsertAfter(random, self);
        atSelection.InsertAfter(self, difficulty);
        atSelection.InsertAfter(difficulty, atSelection.Create(OpCodes.Call, scaleRoll));
    }

    private static Instruction LoadFieldIn(MethodDefinition method, FieldDefinition field) =>
        method.Body.Instructions.Single(instruction => instruction.OpCode == OpCodes.Ldfld && instruction.Operand == field);

    private static void ApplyVipTargetStage(ModuleDefinition module, TypeDefinition promotions)
    {
        MethodDefinition readStage = AddSettingsReader(module, promotions, "ReadPartyAnimalVipStage", IniConfiguration.VipStage, 0, 1, LastCampaignStage);
        MethodDefinition generate = Method(promotions, "generatePromocja");
        TypeDefinition promotion = promotions.NestedTypes.Single(type => type.Name == "cPromocja");
        VariableDefinition record = generate.Body.Variables.Single(variable => variable.VariableType.FullName == promotion.FullName);
        var target = new VariableDefinition(module.TypeSystem.Int32);
        generate.Body.Variables.Add(target);

        Instruction vipTypeCheck = generate.Body.Instructions.Single(instruction =>
            instruction.OpCode == OpCodes.Bne_Un && instruction.Previous.OpCode == OpCodes.Ldc_I4_8);
        Instruction selectRandom = vipTypeCheck.Next;
        Instruction assignDates = (Instruction)vipTypeCheck.Operand;
        MethodDefinition isUnlocked = Method(module.GetType("StageDataNormalConsole"), "IsStageUnlocked");

        ILProcessor il = generate.Body.GetILProcessor();
        Instruction assignTarget = il.Create(OpCodes.Ldloc, record);
        // Run after the original VIP roll and before the game picks a random stage.
        foreach (Instruction instruction in new[]
        {
            il.Create(OpCodes.Call, readStage),
            il.Create(OpCodes.Stloc, target),
            il.Create(OpCodes.Ldloc, target),
            il.Create(OpCodes.Brfalse, selectRandom),
            il.Create(OpCodes.Ldloc, target),
            il.Create(OpCodes.Call, isUnlocked),
            il.Create(OpCodes.Brtrue, assignTarget),
            il.Create(OpCodes.Ret),
            assignTarget,
            il.Create(OpCodes.Ldloc, target),
            il.Create(OpCodes.Stfld, Field(promotion, "stage")),
            il.Create(OpCodes.Br, assignDates),
        })
        {
            il.InsertBefore(selectRandom, instruction);
        }
    }

    private static MethodDefinition AddChanceResolver(ModuleDefinition module, TypeDefinition owner)
    {
        var method = new MethodDefinition("ResolvePartyAnimalChance", MethodAttributes.Assembly | MethodAttributes.Static, module.TypeSystem.Single);
        method.Parameters.Add(new ParameterDefinition("gameChance", ParameterAttributes.None, module.TypeSystem.Single));
        method.Parameters.Add(new ParameterDefinition("percentage", ParameterAttributes.None, module.TypeSystem.Int32));
        owner.Methods.Add(method);
        ILProcessor il = method.Body.GetILProcessor();
        Instruction useDefault = il.Create(OpCodes.Ldarg_0);
        Instruction usePercentage = il.Create(OpCodes.Ldarg_1);
        il.Emit(OpCodes.Ldarg_1);
        il.Emit(OpCodes.Ldc_I4_0);
        il.Emit(OpCodes.Blt, useDefault);
        il.Emit(OpCodes.Ldarg_1);
        il.Emit(OpCodes.Brtrue, usePercentage);
        // The original roll is inclusive, so zero needs a threshold below zero.
        il.Emit(OpCodes.Ldc_R4, -1f);
        il.Emit(OpCodes.Ret);
        il.Append(usePercentage);
        il.Emit(OpCodes.Conv_R4);
        il.Emit(OpCodes.Ldc_R4, 100f);
        il.Emit(OpCodes.Div);
        il.Emit(OpCodes.Ret);
        il.Append(useDefault);
        il.Emit(OpCodes.Ret);
        return method;
    }

    private static MethodDefinition AddCardChanceRefresh(ModuleDefinition module, TypeDefinition cards,
        FieldDefinition cardChance, MethodDefinition readChance, MethodDefinition readStage, MethodReference log)
    {
        var method = new MethodDefinition("RefreshPartyAnimalCardChance", MethodAttributes.Assembly | MethodAttributes.Static, module.TypeSystem.Void);
        cards.Methods.Add(method);
        ILProcessor il = method.Body.GetILProcessor();
        TypeDefinition gameSettings = module.GetType("GameSettings");
        var target = new VariableDefinition(module.TypeSystem.Int32);
        method.Body.Variables.Add(target);
        method.Body.InitLocals = true;
        Instruction applyChance = il.Create(OpCodes.Call, readChance);
        Instruction useDefault = il.Create(OpCodes.Ldc_I4_0);
        Instruction store = il.Create(OpCodes.Stsfld, cardChance);
        il.Emit(OpCodes.Call, Method(gameSettings, "get_IsSelectedNormalStage"));
        il.Emit(OpCodes.Brfalse, useDefault);
        il.Emit(OpCodes.Call, readStage);
        il.Emit(OpCodes.Stloc, target);
        il.Emit(OpCodes.Ldloc, target);
        il.Emit(OpCodes.Brfalse, applyChance);
        il.Emit(OpCodes.Ldloc, target);
        il.Emit(OpCodes.Call, Method(gameSettings, "get_SelectedStage"));
        il.Emit(OpCodes.Bne_Un, useDefault);
        il.Append(applyChance);
        il.Emit(OpCodes.Ldc_I4_1);
        il.Emit(OpCodes.Add);
        il.Emit(OpCodes.Br, store);
        il.Append(useDefault);
        il.Append(store);
        EmitCardEligibilityLog(module, il, cards, cardChance, log);
        il.Emit(OpCodes.Ret);
        return method;
    }

    private static void EmitCardEligibilityLog(ModuleDefinition module, ILProcessor il, TypeDefinition cards,
        FieldDefinition cardChance, MethodReference log)
    {
        MethodReference getSingleton = Method(cards, "Awake").Body.Instructions
            .Select(instruction => instruction.Operand).OfType<MethodReference>()
            .Single(method => method.Name == "get_singleton" && method.DeclaringType.FullName == cards.BaseType.FullName);
        var isSingletonCreated = new MethodReference("get_IsSingletonCreated", module.TypeSystem.Boolean,
            getSingleton.DeclaringType);
        FieldDefinition available = Field(cards, "m_vCardsAvailable");
        MethodReference getCount = Method(cards, "GetRandomCard").Body.Instructions
            .Select(instruction => instruction.Operand).OfType<MethodReference>()
            .Single(method => method.Name == "get_Count" && method.DeclaringType.FullName == available.FieldType.FullName);
        var concat = new MethodReference("Concat", module.TypeSystem.String, module.TypeSystem.String);
        concat.Parameters.Add(new ParameterDefinition(module.TypeSystem.Object));
        concat.Parameters.Add(new ParameterDefinition(module.TypeSystem.Object));
        var cardManager = new VariableDefinition(cards);
        il.Body.Variables.Add(cardManager);

        Instruction done = il.Create(OpCodes.Nop);
        Instruction reportCount = il.Create(OpCodes.Ldstr, "[SkyForceAnniversaryTools] Cards eligible to drop: ");
        il.Emit(OpCodes.Ldsfld, cardChance);
        il.Emit(OpCodes.Brfalse, done);
        il.Emit(OpCodes.Call, isSingletonCreated);
        il.Emit(OpCodes.Brfalse, done);
        il.Emit(OpCodes.Call, getSingleton);
        il.Emit(OpCodes.Stloc, cardManager);
        il.Emit(OpCodes.Ldloc, cardManager);
        il.Emit(OpCodes.Ldfld, Field(cards, "m_bActive"));
        il.Emit(OpCodes.Brtrue, reportCount);
        il.Emit(OpCodes.Ldstr, "[SkyForceAnniversaryTools] Card drops are locked until Stage 1 is complete.");
        il.Emit(OpCodes.Call, log);
        il.Emit(OpCodes.Br, done);

        il.Append(reportCount);
        il.Emit(OpCodes.Ldloc, cardManager);
        il.Emit(OpCodes.Ldfld, available);
        il.Emit(OpCodes.Callvirt, getCount);
        il.Emit(OpCodes.Box, module.TypeSystem.Int32);
        il.Emit(OpCodes.Call, concat);
        il.Emit(OpCodes.Call, log);
        il.Append(done);
    }

    private static MethodDefinition AddCardRollScaler(ModuleDefinition module, TypeDefinition cards,
        FieldDefinition cardChance, MethodDefinition originalSelection)
    {
        var method = new MethodDefinition("ScalePartyAnimalCardRoll", MethodAttributes.Private | MethodAttributes.Static, module.TypeSystem.Single);
        method.Parameters.Add(new ParameterDefinition("roll", ParameterAttributes.None, module.TypeSystem.Single));
        method.Parameters.Add(new ParameterDefinition("manager", ParameterAttributes.None, cards));
        method.Parameters.Add(new ParameterDefinition("difficulty", ParameterAttributes.None, originalSelection.Parameters[0].ParameterType));
        method.Body.InitLocals = true;
        cards.Methods.Add(method);

        FieldDefinition allCards = Field(cards, "_AllCards");
        FieldDefinition available = Field(cards, "m_vCardsAvailable");
        TypeDefinition cardType = module.GetType("TCard");
        MethodReference containsKey = Method(cards, "EvBtnStartGamePressed").Body.Instructions
            .Select(instruction => instruction.Operand).OfType<MethodReference>()
            .Single(reference => reference.Name == "ContainsKey" && reference.DeclaringType.FullName == available.FieldType.FullName);

        var index = new VariableDefinition(module.TypeSystem.Int32);
        var card = new VariableDefinition(cardType);
        var highest = new VariableDefinition(module.TypeSystem.Single);
        var chance = new VariableDefinition(module.TypeSystem.Single);
        method.Body.Variables.Add(index);
        method.Body.Variables.Add(card);
        method.Body.Variables.Add(highest);
        method.Body.Variables.Add(chance);

        ILProcessor il = method.Body.GetILProcessor();
        Instruction originalRoll = il.Create(OpCodes.Ldarg_0);
        Instruction checkLength = il.Create(OpCodes.Ldloc, index);
        Instruction loadCard = il.Create(OpCodes.Ldarg_1);
        Instruction advance = il.Create(OpCodes.Ldloc, index);
        il.Emit(OpCodes.Ldsfld, cardChance);
        il.Emit(OpCodes.Ldc_I4_1);
        il.Emit(OpCodes.Ble, originalRoll);
        il.Emit(OpCodes.Br, checkLength);

        il.Append(loadCard);
        il.Emit(OpCodes.Ldfld, allCards);
        il.Emit(OpCodes.Ldloc, index);
        il.Emit(OpCodes.Ldelem_Ref);
        il.Emit(OpCodes.Stloc, card);
        il.Emit(OpCodes.Ldarg_1);
        il.Emit(OpCodes.Ldfld, available);
        il.Emit(OpCodes.Ldloc, card);
        il.Emit(OpCodes.Ldfld, Field(cardType, "_CardID"));
        il.Emit(OpCodes.Callvirt, containsKey);
        il.Emit(OpCodes.Brfalse, advance);

        // Use the same effective chance as the game's candidate selection.
        il.Emit(OpCodes.Ldloc, card);
        il.Emit(OpCodes.Ldarg_2);
        il.Emit(OpCodes.Callvirt, Method(cardType, "GetProbability"));
        il.Emit(OpCodes.Dup);
        il.Emit(OpCodes.Ldarg_1);
        il.Emit(OpCodes.Call, Method(cards, "get_ExtraLuckModificator"));
        il.Emit(OpCodes.Mul);
        il.Emit(OpCodes.Add);
        il.Emit(OpCodes.Stloc, chance);
        il.Emit(OpCodes.Ldloc, chance);
        il.Emit(OpCodes.Ldloc, highest);
        il.Emit(OpCodes.Ble_Un, advance);
        il.Emit(OpCodes.Ldloc, chance);
        il.Emit(OpCodes.Stloc, highest);

        il.Append(advance);
        il.Emit(OpCodes.Ldc_I4_1);
        il.Emit(OpCodes.Add);
        il.Emit(OpCodes.Stloc, index);
        il.Append(checkLength);
        il.Emit(OpCodes.Ldarg_1);
        il.Emit(OpCodes.Ldfld, allCards);
        il.Emit(OpCodes.Ldlen);
        il.Emit(OpCodes.Conv_I4);
        il.Emit(OpCodes.Blt, loadCard);

        // Condition the original draw on a hit while preserving relative card rarity.
        il.Emit(OpCodes.Ldloc, highest);
        il.Emit(OpCodes.Ldc_R4, 1f);
        il.Emit(OpCodes.Bge, originalRoll);
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldloc, highest);
        il.Emit(OpCodes.Mul);
        il.Emit(OpCodes.Ret);
        il.Append(originalRoll);
        il.Emit(OpCodes.Ret);
        return method;
    }
}
