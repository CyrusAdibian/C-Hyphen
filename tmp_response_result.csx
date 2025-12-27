#r "/Users/cyrusadibian/.nuget/packages/system.clientmodel/1.8.1/lib/netstandard2.0/System.ClientModel.dll"
#r "/Users/cyrusadibian/.nuget/packages/openai/2.8.0/lib/netstandard2.0/OpenAI.dll"
using System;
using System.Linq;
using OpenAI.Responses;

foreach (var p in typeof(ResponseResult).GetProperties())
{
    Console.WriteLine($"{p.PropertyType.Name} {p.Name}");
}
