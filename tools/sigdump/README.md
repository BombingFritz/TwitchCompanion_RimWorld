# sigdump

Kleines Entwicklerwerkzeug: liest aus einer .NET-DLL die öffentlichen Felder und Methoden bestimmter Typen samt Parameternamen, ohne die DLL zu laden. Damit lassen sich RimWorld-Schnittstellen in der Referenz-DLL (`Krafs.Rimworld.Ref`) prüfen, bevor man sie benutzt (die Suche mit `strings` ist unzuverlässig, weil Namen dort zusammengelegt sind). Nicht Teil der Mod.

```
cd tools/sigdump && dotnet build
dotnet bin/Debug/net8.0/sigdump.dll ~/.nuget/packages/krafs.rimworld.ref/1.6.4871/ref/net472/Assembly-CSharp.dll LordJob_Kidnap Lord PawnGenerationRequest
```
