using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;

namespace CSS
{
    public class CSS_AuthIPath
    {
        public static readonly List<CSS_AuthIPath> CAIP = new();

        public Guid ID { get; }
        public string PublicKeyXml { get; }
        public string GAK { get; }
        public string FileName { get; }
        public string FilePath { get; }
        public DateTime ProducedDate { get; }
        public DateTime ExpireDate { get; }

        private static readonly RSACryptoServiceProvider rsa = new(2048);

        public CSS_AuthIPath(string fileName, string filePath)
        {
            ID = Guid.NewGuid();
            PublicKeyXml = rsa.ToXmlString(false);
            GAK = string.Empty;

            FileName = fileName;
            FilePath = filePath;

            ProducedDate = DateTime.UtcNow;
            ExpireDate = ProducedDate.AddMinutes(1);

            CAIP.Add(this);
        }
    }
}
