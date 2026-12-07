using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Data.OleDb;
using System.IO;
using System.Windows.Forms;
using NppDB.Comm;
using NppDB.MSAccess;

namespace NppDB.AccessPostgres
{
    [ConnectAttr(Id="MSAccessConnect", Title="Microsoft Access")]
    public sealed class AccessConnect : DatabaseNode
    {
        protected override string IconResource { get { return "Access.png"; } }
        public override string GetDefaultTitle() { return Path.GetFileName(ServerAddress); }

        public override bool CheckLogin()
        {
            if (!File.Exists(ServerAddress))
            {
                using (var choice = new FrmMsAccessConnect())
                {
                    if (choice.ShowDialog() != DialogResult.OK) return false;
                    using (FileDialog file = choice.IsNew ? (FileDialog)new SaveFileDialog() : new OpenFileDialog())
                    {
                        file.Filter = choice.IsNew ? "Access database (*.accdb)|*.accdb" :
                            "Access databases (*.mdb, *.accdb)|*.mdb;*.accdb";
                        file.DefaultExt = "accdb";
                        if (file.ShowDialog() != DialogResult.OK) return false;
                        if (choice.IsNew)
                        {
                            if (File.Exists(file.FileName)) throw new IOException("Choose a new filename to create a database.");
                            using (var template = GetType().Assembly.GetManifestResourceStream("NppDB.AccessPostgres.Resources.empty.accdb"))
                            using (var dest = new FileStream(file.FileName, FileMode.CreateNew, FileAccess.Write))
                                template.CopyTo(dest);
                        }
                        ServerAddress = file.FileName;
                        if (choice.IsNew) { Password = ""; return true; }
                    }
                }
            }
            using (var login = new FrmPassword())
            {
                if (login.ShowDialog() != DialogResult.OK) return false;
                Password = login.Password;
            }
            return true;
        }

        protected override DbConnection CreateConnection()
        {
            string provider = "Microsoft.ACE.OLEDB.12.0";
            if (Type.GetTypeFromProgID(provider) == null)
            {
                provider = "Microsoft.ACE.OLEDB.16.0";
                if (Type.GetTypeFromProgID(provider) == null)
                    throw new InvalidOperationException("Microsoft Access requires a 64-bit Microsoft ACE OLE DB provider (12.0 or 16.0).");
            }
            var builder = new OleDbConnectionStringBuilder { Provider = provider, DataSource = ServerAddress, OleDbServices = -4 };
            if (!string.IsNullOrEmpty(Password)) builder["Jet OLEDB:Database Password"] = Password;
            return new OleDbConnection(builder.ConnectionString);
        }

        protected override void ReadCatalog(DbConnection db, List<TreeNode> roots)
        {
            var tables = new TreeNode("Tables");
            var views = new TreeNode("Views");
            using (var catalog = ((OleDbConnection)db).GetOleDbSchemaTable(OleDbSchemaGuid.Tables, null))
            foreach (DataRow row in catalog.Rows)
            {
                string kind = Convert.ToString(row["TABLE_TYPE"]);
                if (kind != "TABLE" && kind != "VIEW" && kind != "LINK") continue;
                string name = Convert.ToString(row["TABLE_NAME"]);
                var group = kind == "VIEW" ? views : tables;
                group.Nodes.Add(Relation(name, "SELECT TOP 100 * FROM [" + name.Replace("]", "]]") + "];"));
            }
            roots.Add(tables); roots.Add(views);
        }
    }
}
