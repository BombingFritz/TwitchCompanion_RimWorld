// SPDX-License-Identifier: AGPL-3.0-or-later
// Twitch Companion for RimWorld – Entwicklerwerkzeug: Signaturen von Typen aus einer .NET-DLL lesen (tools/sigdump/README.md).
using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

var path = args[0];
var wanted = args.Skip(1).ToHashSet();
using var fs = File.OpenRead(path);
using var pe = new PEReader(fs);
var md = pe.GetMetadataReader();
var prov = new Prov(md);
foreach (var th in md.TypeDefinitions)
{
    var t = md.GetTypeDefinition(th);
    string name = md.GetString(t.Name);
    if (!wanted.Contains(name)) continue;
    string baseName = t.BaseType.IsNil ? "" : prov.TypeName(t.BaseType);
    Console.WriteLine($"== {md.GetString(t.Namespace)}.{name} : {baseName}");
    foreach (var fh in t.GetFields())
    {
        var f = md.GetFieldDefinition(fh);
        var ft = f.DecodeSignature(prov, null);
        Console.WriteLine($"  field {((f.Attributes & System.Reflection.FieldAttributes.Public)!=0?"public ":"")}{((f.Attributes & System.Reflection.FieldAttributes.Static)!=0?"static ":"")}{ft} {md.GetString(f.Name)}");
    }
    foreach (var mh in t.GetMethods())
    {
        var m = md.GetMethodDefinition(mh);
        if ((m.Attributes & System.Reflection.MethodAttributes.Public) == 0) continue;
        var sig = m.DecodeSignature(prov, null);
        var pnames = m.GetParameters().Select(p => md.GetParameter(p)).Where(p => p.SequenceNumber > 0).OrderBy(p => p.SequenceNumber).Select(p => md.GetString(p.Name)).ToList();
        var ps = sig.ParameterTypes.Select((pt, i) => pt + " " + (i < pnames.Count ? pnames[i] : "?"));
        Console.WriteLine($"  {((m.Attributes & System.Reflection.MethodAttributes.Static)!=0?"static ":"")}{sig.ReturnType} {md.GetString(m.Name)}({string.Join(", ", ps)})");
    }
}

class Prov : ISignatureTypeProvider<string, object>
{
    readonly MetadataReader md; public Prov(MetadataReader m) { md = m; }
    public string TypeName(EntityHandle h) => h.Kind switch {
        HandleKind.TypeDefinition => md.GetString(md.GetTypeDefinition((TypeDefinitionHandle)h).Name),
        HandleKind.TypeReference => md.GetString(md.GetTypeReference((TypeReferenceHandle)h).Name),
        HandleKind.TypeSpecification => "spec", _ => "?" };
    public string GetArrayType(string e, ArrayShape s) => e + "[,]";
    public string GetByReferenceType(string e) => "ref " + e;
    public string GetFunctionPointerType(MethodSignature<string> s) => "fnptr";
    public string GetGenericInstantiation(string g, ImmutableArray<string> a) => g + "<" + string.Join(",", a) + ">";
    public string GetGenericMethodParameter(object c, int i) => "!!" + i;
    public string GetGenericTypeParameter(object c, int i) => "!" + i;
    public string GetModifiedType(string m, string u, bool r) => u;
    public string GetPinnedType(string e) => e;
    public string GetPointerType(string e) => e + "*";
    public string GetPrimitiveType(PrimitiveTypeCode c) => c.ToString();
    public string GetSZArrayType(string e) => e + "[]";
    public string GetTypeFromDefinition(MetadataReader r, TypeDefinitionHandle h, byte k) => r.GetString(r.GetTypeDefinition(h).Name);
    public string GetTypeFromReference(MetadataReader r, TypeReferenceHandle h, byte k) => r.GetString(r.GetTypeReference(h).Name);
    public string GetTypeFromSpecification(MetadataReader r, object c, TypeSpecificationHandle h, byte k) => "spec";
}
