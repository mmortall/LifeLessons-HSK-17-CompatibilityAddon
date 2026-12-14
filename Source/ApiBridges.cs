using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Reflection.Emit;
using HarmonyLib;
using Verse;

namespace LifeLessonsHskAddon;

internal sealed class SignatureTypes(Module module) : ISignatureTypeProvider<Type, (Type[] Types, Type[] Methods)>
{
    public Type GetArrayType(Type elementType, ArrayShape shape) => elementType.MakeArrayType(shape.Rank);
    public Type GetByReferenceType(Type elementType) => elementType.MakeByRefType();
    public Type GetFunctionPointerType(MethodSignature<Type> signature) => throw new NotSupportedException("Function pointer in dependency signature");
    public Type GetGenericInstantiation(Type genericType, ImmutableArray<Type> typeArguments) => genericType.MakeGenericType(typeArguments.ToArray());
    public Type GetGenericMethodParameter((Type[] Types, Type[] Methods) c, int index) => c.Methods[index];
    public Type GetGenericTypeParameter((Type[] Types, Type[] Methods) c, int index) => c.Types[index];
    public Type GetModifiedType(Type modifier, Type unmodifiedType, bool isRequired) => unmodifiedType;
    public Type GetPinnedType(Type elementType) => elementType;
    public Type GetPointerType(Type elementType) => elementType.MakePointerType();
    public Type GetPrimitiveType(PrimitiveTypeCode code) => code switch
    {
        PrimitiveTypeCode.Void => typeof(void), PrimitiveTypeCode.Boolean => typeof(bool),
        PrimitiveTypeCode.Char => typeof(char), PrimitiveTypeCode.SByte => typeof(sbyte),
        PrimitiveTypeCode.Byte => typeof(byte), PrimitiveTypeCode.Int16 => typeof(short),
        PrimitiveTypeCode.UInt16 => typeof(ushort), PrimitiveTypeCode.Int32 => typeof(int),
        PrimitiveTypeCode.UInt32 => typeof(uint), PrimitiveTypeCode.Int64 => typeof(long),
        PrimitiveTypeCode.UInt64 => typeof(ulong), PrimitiveTypeCode.Single => typeof(float),
        PrimitiveTypeCode.Double => typeof(double), PrimitiveTypeCode.String => typeof(string),
        PrimitiveTypeCode.IntPtr => typeof(IntPtr), PrimitiveTypeCode.UIntPtr => typeof(UIntPtr),
        PrimitiveTypeCode.Object => typeof(object), _ => throw new NotSupportedException(code.ToString())
    };
    public Type GetSZArrayType(Type elementType) => elementType.MakeArrayType();
    public Type GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind) => ApiBridges.ResolveType(module, MetadataTokens.GetToken(handle), null, null);
    public Type GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind) => ApiBridges.ResolveType(module, MetadataTokens.GetToken(handle), null, null);
    public Type GetTypeFromSpecification(MetadataReader reader, (Type[] Types, Type[] Methods) context, TypeSpecificationHandle handle, byte rawTypeKind) => reader.GetTypeSpecification(handle).DecodeSignature(this, context);
}

internal static class ApiBridges
{
    internal static Module Dependency = null!;
    private static PEReader pe = null!;
    internal static MetadataReader Metadata => metadata;
    private static MetadataReader metadata = null!;
    private static readonly Dictionary<(int, string), MethodInfo> bridges = [];
    internal static readonly Dictionary<MethodInfo, MethodInfo> BaseConstructors = [];
    internal static int Count => bridges.Count;
    internal static bool IsBridge(MethodInfo method) => bridges.Values.Contains(method);

    internal static void Open(Assembly dependency)
    {
        Dependency = dependency.ManifestModule;
        pe = new PEReader(File.OpenRead(dependency.Location));
        metadata = pe.GetMetadataReader();
    }

    internal static IEnumerable<CodeInstruction> ReaderTranspiler(IEnumerable<CodeInstruction> instructions)
    {
        var resolve = AccessTools.Method(typeof(Module), nameof(Module.ResolveMethod), [typeof(int), typeof(Type[]), typeof(Type[])]);
        foreach (var instruction in instructions)
        {
            if (instruction.Calls(resolve))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = AccessTools.Method(typeof(ApiBridges), nameof(ResolveMethod));
            }
            var resolveField = AccessTools.Method(typeof(Module), nameof(Module.ResolveField), [typeof(int), typeof(Type[]), typeof(Type[])]);
            if (instruction.Calls(resolveField)) { instruction.opcode = OpCodes.Call; instruction.operand = AccessTools.Method(typeof(FieldBridges), nameof(FieldBridges.ResolveField)); }
            yield return instruction;
        }
    }

    internal static Type ResolveType(Module module, int token, Type[]? types, Type[]? methods)
    {
        try { return module.ResolveType(token, types, methods); }
        catch (TypeLoadException) when (module == Dependency)
        {
            var handle = MetadataTokens.EntityHandle(token);
            if (handle.Kind == HandleKind.TypeReference)
            {
                var reference = metadata.GetTypeReference((TypeReferenceHandle)handle);
                if (metadata.GetString(reference.Namespace) == "Verse" && metadata.GetString(reference.Name) == "IngredientValueGetter") return typeof(RimWorld.IngredientValueGetter);
            }
            throw;
        }
    }

    internal static MethodBase ResolveMethod(Module module, int token, Type[]? types, Type[]? methods)
    {
        try { return module.ResolveMethod(token, types, methods)!; }
        catch (Exception exception) when (module == Dependency && exception is MissingMethodException or ArgumentException or TypeLoadException)
        {
            return Build(token, types ?? [], methods ?? []);
        }
    }

    private static MethodInfo Build(int token, Type[] types, Type[] methods)
    {
        var key = (token, string.Join(";", types.Concat(methods).Select(t => t.AssemblyQualifiedName)));
        if (bridges.TryGetValue(key, out var cached)) return cached;
        var handle = MetadataTokens.EntityHandle(token);
        var provider = new SignatureTypes(Dependency);
        if (handle.Kind == HandleKind.MethodSpecification)
        {
            var spec = metadata.GetMethodSpecification((MethodSpecificationHandle)handle);
            methods = spec.DecodeSignature(provider, (types, methods)).ToArray();
            handle = spec.Method;
        }
        if (handle.Kind != HandleKind.MemberReference) throw new NotSupportedException($"Unsupported missing method token {token:X8}");
        var reference = metadata.GetMemberReference((MemberReferenceHandle)handle);
        Type owner = reference.Parent.Kind == HandleKind.TypeSpecification
            ? provider.GetTypeFromSpecification(metadata, (types, methods), (TypeSpecificationHandle)reference.Parent, 0)
            : ResolveType(Dependency, MetadataTokens.GetToken(reference.Parent), types, methods);
        if (owner.IsGenericType) types = owner.GetGenericArguments();
        var signature = reference.DecodeMethodSignature(provider, (types, methods));
        string name = metadata.GetString(reference.Name);
        Type[] oldParameters = signature.ParameterTypes.ToArray();
        var explicitBridge = ExplicitBridges.Find(owner, name, methods);
        if (explicitBridge is not null)
        {
            var expected = signature.Header.IsInstance ? new[] { owner }.Concat(oldParameters) : oldParameters;
            if (explicitBridge.ReturnType != signature.ReturnType || !explicitBridge.GetParameters().Select(p => p.ParameterType).SequenceEqual(expected)) throw new InvalidOperationException($"Explicit bridge signature mismatch: {owner.FullName}.{name}");
            bridges.Add(key, explicitBridge); return explicitBridge;
        }
        var candidates = name == ".ctor"
            ? owner.GetConstructors(AccessTools.all).Where(c => !c.IsStatic).Cast<MethodBase>()
            : owner.GetMethods(AccessTools.all).Where(m => m.Name == name && m.IsStatic != signature.Header.IsInstance).Cast<MethodBase>();
        var matching = new List<MethodBase>();
        foreach (var candidate in candidates)
        {
            MethodBase method = candidate;
            if (candidate is MethodInfo { IsGenericMethodDefinition: true } generic)
            {
                if (generic.GetGenericArguments().Length != methods.Length) continue;
                method = generic.MakeGenericMethod(methods);
            }
            var parameters = method.GetParameters();
            if (parameters.Length < oldParameters.Length) continue;
            if (!oldParameters.SequenceEqual(parameters.Take(oldParameters.Length).Select(p => p.ParameterType))) continue;
            if (parameters.Skip(oldParameters.Length).Any(p => !p.IsOptional)) continue;
            if (method is MethodInfo info && info.ReturnType != signature.ReturnType) continue;
            matching.Add(method);
        }
        if (matching.Count != 1) throw new MissingMethodException($"No unique optional-argument bridge for {owner.FullName}.{name} ({oldParameters.Length} arguments), candidates={matching.Count}");
        var target = matching[0];
        bool constructor = target is ConstructorInfo;
        var input = signature.Header.IsInstance && !constructor ? new[] { owner }.Concat(oldParameters).ToArray() : oldParameters;
        var bridge = EmitBridge(owner, target, input, constructor ? owner : signature.ReturnType, false);
        bridges.Add(key, bridge);
        if (constructor)
            BaseConstructors.Add(bridge, EmitBridge(owner, target, new[] { owner }.Concat(oldParameters).ToArray(), typeof(void), true));
        Log.Message($"[LL-HSK] Runtime API bridge: {owner.FullName}.{name} -> {target.GetParameters().Length} arguments");
        return bridge;
    }

    private static MethodInfo EmitBridge(Type owner, MethodBase target, Type[] input, Type result, bool baseConstructor)
    {
        var bridge = new DynamicMethod("LLHsk_" + owner.Name + "_" + target.Name, result, input, typeof(ApiBridges).Module, true);
        var il = bridge.GetILGenerator();
        for (int i = 0; i < input.Length; i++) il.Emit(OpCodes.Ldarg, i);
        int offset = target.IsStatic || target is ConstructorInfo && !baseConstructor ? 0 : 1;
        foreach (var parameter in target.GetParameters().Skip(input.Length - offset)) EmitDefault(il, parameter);
        if (target is ConstructorInfo ctor) il.Emit(baseConstructor ? OpCodes.Call : OpCodes.Newobj, ctor);
        else il.Emit(target.IsStatic || owner.IsValueType ? OpCodes.Call : OpCodes.Callvirt, (MethodInfo)target);
        il.Emit(OpCodes.Ret);
        return bridge;
    }

    private static void EmitDefault(ILGenerator il, ParameterInfo parameter)
    {
        object? value = parameter.DefaultValue;
        if (value is null || value is DBNull || value is Missing)
        {
            if (!parameter.ParameterType.IsValueType) il.Emit(OpCodes.Ldnull);
            else { var local = il.DeclareLocal(parameter.ParameterType); il.Emit(OpCodes.Ldloca, local); il.Emit(OpCodes.Initobj, parameter.ParameterType); il.Emit(OpCodes.Ldloc, local); }
        }
        else if (value is string text) il.Emit(OpCodes.Ldstr, text);
        else if (value is float single) il.Emit(OpCodes.Ldc_R4, single);
        else if (value is double dbl) il.Emit(OpCodes.Ldc_R8, dbl);
        else if (value is long lng) il.Emit(OpCodes.Ldc_I8, lng);
        else if (value is bool boolean) il.Emit(boolean ? OpCodes.Ldc_I4_1 : OpCodes.Ldc_I4_0);
        else il.Emit(OpCodes.Ldc_I4, Convert.ToInt32(value));
    }

    internal static IEnumerable<CodeInstruction> DependencyTranspiler(IEnumerable<CodeInstruction> instructions)
    {
        foreach (var instruction in instructions)
        {
            FieldBridges.Rewrite(instruction);
            if (instruction.operand is MethodInfo dynamicMethod && bridges.Values.Contains(dynamicMethod))
            {
                if (instruction.opcode == OpCodes.Call && BaseConstructors.TryGetValue(dynamicMethod, out var baseBridge)) instruction.operand = baseBridge;
                instruction.opcode = OpCodes.Call;
            }
            yield return instruction;
        }
    }
}
