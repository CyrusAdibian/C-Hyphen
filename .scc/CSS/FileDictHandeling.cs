using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.ComponentModel;
using System.IO;
using System.IO.Enumeration;
using System.Reflection;
using System.Runtime.Serialization;
using Microsoft.VisualBasic;

namespace CSS
{
    public class FD_Handeling
    {
        public string output = "[OUTPUT]";
        private readonly string crPath = Directory.GetCurrentDirectory();

        public List<CSS_AuthIPath> MainFs_Handeling()
        {
            var filesList = new List<CSS_AuthIPath>();

            foreach (var file in Directory.EnumerateFiles(crPath, "*.*", SearchOption.AllDirectories))
            {
                filesList.Add(new CSS_AuthIPath(
                    Path.GetFileName(file),
                    file));
            }

            return filesList;
        }
    }
}