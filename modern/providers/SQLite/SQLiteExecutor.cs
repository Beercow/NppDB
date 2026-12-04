using System;
using System.Data;
using System.Data.SQLite;
using System.Threading;
using NppDB.Comm;

namespace NppDB.SQLite
{
    public class SQLiteExecutor : ISQLExecutor
    {
        protected Func<SQLiteConnection> _connector;
        private readonly object stateLock = new object();
        private bool running;
        private bool stopping;
        private SQLiteConnection activeConnection;

        public SQLiteExecutor(Func<SQLiteConnection> connector)
        {
            _connector = connector;
        }

        public virtual void Execute(string sqlQuery, Action<Exception, DataTable> callback)
        {
            lock (stateLock)
            {
                if (running) throw new InvalidOperationException("A SQLite query is already running.");
                var worker = new Thread(() => RunQuery(sqlQuery, callback)) { IsBackground = true };
                running = true;
                try { worker.Start(); }
                catch { running = false; throw; }
            }
        }

        private void RunQuery(string sqlQuery, Action<Exception, DataTable> callback)
        {
            var rows = new DataTable();
            Exception error = null;
            try
            {
                using (var connection = _connector())
                {
                    connection.Open();
                    lock (stateLock)
                    {
                        if (stopping) throw new OperationCanceledException();
                        activeConnection = connection;
                    }
                    try
                    {
                        using (var command = new SQLiteCommand(sqlQuery, connection))
                        using (var reader = command.ExecuteReader())
                            rows.Load(reader);
                    }
                    finally
                    {
                        lock (stateLock) activeConnection = null;
                    }
                }
            }
            catch (Exception ex) { error = ex; }
            lock (stateLock)
            {
                if (stopping) error = new OperationCanceledException("SQLite query stopped.", error);
                running = false;
                stopping = false;
            }
            callback(error, error == null ? rows : null);
        }

        public virtual bool CanExecute()
        {
            lock (stateLock) return !running;
        }

        public virtual void Stop()
        {
            lock (stateLock)
            {
                if (!running || stopping) return;
                stopping = true;
                if (activeConnection != null) activeConnection.Cancel();
            }
        }

        public virtual bool CanStop()
        {
            lock (stateLock) return running && !stopping;
        }
    }
}
