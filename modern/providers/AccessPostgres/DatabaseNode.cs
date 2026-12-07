using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Drawing;
using System.Windows.Forms;
using System.Xml.Serialization;
using NppDB.Comm;

namespace NppDB.AccessPostgres
{
    public abstract class DatabaseNode : TreeNode, IDBConnect, INppDBCommandClient, IRefreshable, IMenuProvider, IIconProvider
    {
        private DbConnection connection;
        private INppDBCommandHost host;

        public string Title { get { return Text; } set { Text = value; } }
        public string Account { get; set; }
        public string ServerAddress { get; set; }
        [XmlIgnore] public string Password { get; set; }
        public bool IsOpened { get { return connection != null && connection.State == ConnectionState.Open; } }
        protected abstract string IconResource { get; }
        protected abstract DbConnection CreateConnection();
        protected abstract void ReadCatalog(DbConnection db, List<TreeNode> roots);
        public abstract string GetDefaultTitle();
        public abstract bool CheckLogin();

        public Bitmap GetIcon()
        {
            using (var stream = GetType().Assembly.GetManifestResourceStream("NppDB.AccessPostgres.Resources." + IconResource))
            using (var bitmap = new Bitmap(stream)) return new Bitmap(bitmap);
        }

        public void SetCommandHost(INppDBCommandHost commandHost) { host = commandHost; }

        public void Connect()
        {
            var next = CreateConnection();
            try { next.Open(); }
            catch { next.Dispose(); throw; }
            Disconnect();
            connection = next;
        }

        public void Disconnect()
        {
            if (connection != null) { connection.Dispose(); connection = null; }
            Nodes.Clear();
        }

        public void Reset() { Disconnect(); Password = null; }

        public void Refresh()
        {
            if (!IsOpened) return;
            var roots = new List<TreeNode>();
            ReadCatalog(connection, roots);
            Nodes.Clear();
            Nodes.AddRange(roots.ToArray());
        }

        protected TreeNode Relation(string title, string sql)
        {
            return new RelationNode(this, title, sql);
        }

        public ContextMenuStrip GetMenu()
        {
            var menu = new ContextMenuStrip();
            menu.Items.Add("Open SQL document", null, (s,e) => OpenDocument(null)).Enabled = IsOpened;
            return menu;
        }

        private void OpenDocument(string sql)
        {
            if (!IsOpened || host == null) return;
            host.Execute(NppDBCommandType.NewFile, null);
            object id = host.Execute(NppDBCommandType.GetActivatedBufferID, null);
            if (!(id is IntPtr) || (IntPtr)id == IntPtr.Zero) return;
            var result = host.Execute(NppDBCommandType.CreateResultView,
                new object[] { id, this, new QueryExecutor(CreateConnection) });
            if (result == null || sql == null) return;
            host.Execute(NppDBCommandType.AppendToCurrentView, new object[] { sql });
            host.Execute(NppDBCommandType.ExecuteSQL, new object[] { id, sql });
        }

        private sealed class RelationNode : TreeNode, IMenuProvider
        {
            private readonly DatabaseNode database;
            private readonly string preview;
            public RelationNode(DatabaseNode owner, string name, string sql) : base(name)
            {
                database = owner; preview = sql; ImageKey = SelectedImageKey = "Table";
            }
            public ContextMenuStrip GetMenu()
            {
                var menu = new ContextMenuStrip();
                menu.Items.Add("Select first 100 rows", null, (s,e) => database.OpenDocument(preview));
                return menu;
            }
        }
    }
}
