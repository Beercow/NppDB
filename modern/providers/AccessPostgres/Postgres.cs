using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Data.Odbc;
using System.Windows.Forms;
using NppDB.Comm;
using NppDB.PostgreSQL;

namespace NppDB.AccessPostgres
{
    [ConnectAttr(Id="PostgreSQLConnect", Title="PostgreSQL")]
    public sealed class PostgresConnect : DatabaseNode
    {
        public int Port { get; set; }
        public string Database { get; set; }
        public string ConnectionName { get; set; }
        public PostgresConnect() { Port = 5432; }
        protected override string IconResource { get { return "PostgreSQL.png"; } }
        public override string GetDefaultTitle() { return string.IsNullOrWhiteSpace(ConnectionName) ? Database : ConnectionName; }

        public override bool CheckLogin()
        {
            using (var form = new frmPostgreSQLConnect { Server = ServerAddress ?? "localhost", Port = Port.ToString(),
                Database = Database, Username = Account, Password = Password, ConnectionName = ConnectionName })
            {
                if (form.ShowDialog() != DialogResult.OK) return false;
                ServerAddress = form.Server; Port = int.Parse(form.Port); Database = form.Database;
                Account = form.Username; Password = form.Password; ConnectionName = form.ConnectionName;
                return true;
            }
        }

        internal static OdbcConnection NewConnection(string server, int port, string database, string user, string password)
        {
            var settings = new OdbcConnectionStringBuilder { Driver = "PostgreSQL Unicode(x64)" };
            settings["Server"] = server;
            settings["Port"] = port;
            settings["Database"] = database;
            settings["Uid"] = user;
            settings["Pwd"] = password ?? "";
            return new OdbcConnection(settings.ConnectionString);
        }
        protected override DbConnection CreateConnection() { return NewConnection(ServerAddress, Port, Database, Account, Password); }

        private static string Quote(string name) { return "\"" + name.Replace("\"", "\"\"") + "\""; }

        protected override void ReadCatalog(DbConnection db, List<TreeNode> roots)
        {
            using (var cmd = db.CreateCommand())
            {
                cmd.CommandText = @"SELECT n.nspname,c.relname FROM pg_catalog.pg_class c
                    JOIN pg_catalog.pg_namespace n ON n.oid=c.relnamespace
                    WHERE c.relkind IN ('r','p','v','m','f') AND n.nspname <> 'information_schema'
                      AND n.nspname !~ '^pg_' AND has_schema_privilege(n.oid,'USAGE')
                      AND has_table_privilege(c.oid,'SELECT') ORDER BY n.nspname,c.relname";
                using (var reader = cmd.ExecuteReader())
                {
                    TreeNode schema = null;
                    while (reader.Read())
                    {
                        string ns = reader.GetString(0), name = reader.GetString(1);
                        if (schema == null || schema.Text != ns)
                        { schema = new TreeNode(ns); roots.Add(schema); }
                        schema.Nodes.Add(Relation(name, "SELECT * FROM " + Quote(ns) + "." + Quote(name) + " LIMIT 100;"));
                    }
                }
            }
        }
    }
}
