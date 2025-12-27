#r "/Users/cyrusadibian/.nuget/packages/system.clientmodel/1.8.1/lib/netstandard2.0/System.ClientModel.dll"
using System;
using System.Linq;
using System.Reflection;

var asm = Assembly.LoadFrom("/Users/cyrusadibian/.nuget/packages/system.clientmodel/1.8.1/lib/netstandard2.0/System.ClientModel.dll");
foreach (var t in asm.GetTypes().Where(t => t.Name.Contains("Exception")).OrderBy(t=>t.FullName))
{
    Console.WriteLine(t.FullName);
}
