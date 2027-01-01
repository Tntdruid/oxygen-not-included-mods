// Lists the Unity members a mod uses and the game itself does not. They can be missing in the game of some
// players, also in the same build, so a mod should stay with what the game uses.
//   dotnet run --project tools/UnityCalls -- <Managed folder> <mod.dll> ...
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

string managed = args[0];
var game = new HashSet<string>();
foreach (string file in Directory.GetFiles(managed, "*.dll"))
    if (!Path.GetFileName(file).StartsWith("System") && !Path.GetFileName(file).StartsWith("UnityEngine.") && Path.GetFileName(file) != "mscorlib.dll")
        game.UnionWith(Calls(file));
// The UI library comes with the game, so what it uses is there too.
game.UnionWith(Calls(Path.Combine(managed, "UnityEngine.UI.dll")));

int found = 0;
foreach (string mod in args.Skip(1))
    foreach (string call in Calls(mod).Where(c => !game.Contains(c)).OrderBy(c => c))
    {
        Console.WriteLine($"{Path.GetFileName(mod)}: {call}");
        found++;
    }
Console.WriteLine(found == 0 ? "Only Unity members that the game uses." : found + " Unity members the game does not use.");
return found == 0 ? 0 : 1;

static HashSet<string> Calls(string file)
{
    var calls = new HashSet<string>();
    using var pe = new PEReader(File.OpenRead(file));
    if (!pe.HasMetadata) return calls;
    MetadataReader reader = pe.GetMetadataReader();
    var names = new Names(reader);
    foreach (TypeReferenceHandle handle in reader.TypeReferences)
    {
        TypeReference type = reader.GetTypeReference(handle);
        if (type.ResolutionScope.Kind == HandleKind.AssemblyReference && IsUnity(reader, type)) calls.Add(names.GetTypeFromReference(reader, handle, 0));
    }
    foreach (MemberReferenceHandle handle in reader.MemberReferences)
    {
        MemberReference member = reader.GetMemberReference(handle);
        if (member.Parent.Kind != HandleKind.TypeReference) continue;
        TypeReference type = reader.GetTypeReference((TypeReferenceHandle)member.Parent);
        if (type.ResolutionScope.Kind != HandleKind.AssemblyReference) continue;
        if (!IsUnity(reader, type)) continue;
        string name = names.GetTypeFromReference(reader, (TypeReferenceHandle)member.Parent, 0) + "." + reader.GetString(member.Name);
        if (member.GetKind() == MemberReferenceKind.Field) { calls.Add(name); continue; }
        MethodSignature<string> sig = member.DecodeMethodSignature(names, null);
        calls.Add($"{name}{(sig.GenericParameterCount > 0 ? "<" + sig.GenericParameterCount + ">" : "")}({string.Join(", ", sig.ParameterTypes)})");
    }
    return calls;
}

static bool IsUnity(MetadataReader reader, TypeReference type)
{
    // One of the game's libraries points at a library that is not in its own list.
    if (type.ResolutionScope.IsNil || MetadataTokens.GetRowNumber(type.ResolutionScope) > reader.AssemblyReferences.Count) return false;
    string library = reader.GetString(reader.GetAssemblyReference((AssemblyReferenceHandle)type.ResolutionScope).Name);
    return library.StartsWith("UnityEngine") || library.StartsWith("Unity.");
}

sealed class Names(MetadataReader r) : ISignatureTypeProvider<string, object>
{
    public string GetPrimitiveType(PrimitiveTypeCode t) => t.ToString();
    public string GetTypeFromReference(MetadataReader _, TypeReferenceHandle h, byte k)
    { var t = r.GetTypeReference(h); return (t.Namespace.IsNil ? "" : r.GetString(t.Namespace) + ".") + r.GetString(t.Name); }
    public string GetTypeFromDefinition(MetadataReader _, TypeDefinitionHandle h, byte k)
    { var t = r.GetTypeDefinition(h); return (t.Namespace.IsNil ? "" : r.GetString(t.Namespace) + ".") + r.GetString(t.Name); }
    public string GetTypeFromSpecification(MetadataReader _, object c, TypeSpecificationHandle h, byte k) => r.GetTypeSpecification(h).DecodeSignature(this, c);
    public string GetSZArrayType(string e) => e + "[]";
    public string GetArrayType(string e, ArrayShape s) => e + "[" + new string(',', s.Rank - 1) + "]";
    public string GetByReferenceType(string e) => "ref " + e;
    public string GetPointerType(string e) => e + "*";
    public string GetPinnedType(string e) => e;
    public string GetModifiedType(string m, string e, bool q) => e;
    public string GetGenericInstantiation(string g, ImmutableArray<string> a) => g + "<" + string.Join(", ", a) + ">";
    public string GetGenericMethodParameter(object c, int i) => "!!" + i;
    public string GetGenericTypeParameter(object c, int i) => "!" + i;
    public string GetFunctionPointerType(MethodSignature<string> s) => "function";
}
