using System;
using System.Data;
using System.Data.Common;
using System.Threading;
using NppDB.Comm;

namespace NppDB.AccessPostgres
{
    internal sealed class QueryExecutor : ISQLExecutor
    {
        private readonly Func<DbConnection> connect;
        private readonly object gate = new object();
        private DbCommand active;
        private bool running, cancelled;

        internal QueryExecutor(Func<DbConnection> factory) { connect = factory; }
        public bool CanExecute() { lock (gate) return !running; }
        public bool CanStop() { lock (gate) return running && !cancelled; }
        public void Stop()
        {
            lock (gate)
            {
                if (!running) return;
                cancelled = true;
                if (active != null) active.Cancel();
            }
        }
        public void Execute(string sql, Action<Exception, DataTable> completed)
        {
            lock (gate)
            {
                if (running) throw new InvalidOperationException("A query is already running.");
                running = true;
                var worker = new Thread(() => Run(sql, completed)) { IsBackground = true };
                try { worker.Start(); } catch { running = false; throw; }
            }
        }
        private void Run(string sql, Action<Exception, DataTable> completed)
        {
            var table = new DataTable();
            Exception error = null;
            try
            {
                using (var db = connect())
                {
                    db.Open();
                    using (var cmd = db.CreateCommand())
                    {
                        cmd.CommandText = sql;
                        lock (gate)
                        {
                            if (cancelled) throw new OperationCanceledException();
                            active = cmd;
                        }
                        try
                        {
                            using (var reader = cmd.ExecuteReader())
                                if (reader.FieldCount > 0) table.Load(reader);
                        }
                        finally { lock (gate) active = null; }
                    }
                }
            }
            catch (Exception ex) { error = ex; }
            lock (gate)
            {
                if (cancelled) error = new OperationCanceledException("Query stopped.", error);
                running = cancelled = false;
            }
            completed(error, error == null ? table : null);
        }
    }
}
