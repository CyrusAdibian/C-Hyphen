using System;
using System.Collections.Generic;
using System.Linq;

namespace C_Hyphen
{
    public class ClassInfo
    {
        public string Name { get; }
        public ClassDecl Decl { get; }
        public List<VarDecl> Fields { get; } = new();
        public List<FunctionDecl> Methods { get; } = new();
        private readonly Dictionary<string, object?> _statics = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _staticMembers = new(StringComparer.OrdinalIgnoreCase);

        public ClassInfo(ClassDecl decl)
        {
            Decl = decl;
            Name = decl.Name;
            foreach (var m in decl.Members)
            {
                if (m is VarDecl vd)
                {
                    Fields.Add(vd);
                    if (vd.Modifiers.Contains("static")) _staticMembers.Add(vd.Name);
                    if (vd.IsConst && vd.Init != null && vd.Modifiers.Contains("static"))
                    {
                        
                        _statics[vd.Name] = null;
                    }
                }
                else if (m is FunctionDecl fd)
                {
                    Methods.Add(fd);
                    if (fd.Modifiers.Contains("static")) _staticMembers.Add(fd.Name);
                }
            }
        }

        public (bool found, object? value) GetStatic(string name)
        {
            if (_statics.TryGetValue(name, out var v)) return (true, v);
            return (false, null);
        }

        public void SetStatic(string name, object? value)
        {
            _statics[name] = value;
        }

        public bool IsStatic(string name) => _staticMembers.Contains(name);

        public FunctionDecl? FindMethod(string name, bool staticOnly)
        {
            return Methods.FirstOrDefault(m =>
                string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase) &&
                (!staticOnly || m.Modifiers.Contains("static")));
        }

        public VarDecl? FindField(string name)
        {
            return Fields.FirstOrDefault(f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase));
        }
    }

    public class InstanceValue
    {
        public ClassInfo Class { get; }
        public Dictionary<string, object?> InstanceFields { get; } = new(StringComparer.OrdinalIgnoreCase);
        public InstanceValue(ClassInfo ci)
        {
            Class = ci;
            foreach (var f in ci.Fields)
            {
                if (f.Modifiers.Contains("static")) continue;
                InstanceFields[f.Name] = null;
            }
        }
    }
}
