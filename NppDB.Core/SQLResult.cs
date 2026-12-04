using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Data;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using NppDB.Comm;

namespace NppDB.Core
{
    public partial class SQLResult : UserControl
    {
        public SQLResult(IDBConnect connect,ISQLExecutor sqlExecutor)
        {
            InitializeComponent();
            NppDB.Comm.PluginTheme.Register(this);
            Init();
            SetConnect(connect, sqlExecutor);
        }

        private void Init()
        {
            this.btnStop.Click += (s, e) =>
            {
                btnStop.Enabled = false;
                try
                {
                    _exec.Stop();
                }
                catch (Exception ex)
                {
                    System.Windows.Forms.MessageBox.Show(ex.Message);
                }
                finally
                {
                    btnStop.Enabled = _exec.CanStop();
                }

            };
            grdResult.RowHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            grdResult.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            grdResult.ColumnHeadersDefaultCellStyle.Padding = new Padding(3);
            grdResult.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            grdResult.AutoSize = false;
            grdResult.AutoGenerateColumns = false;
            grdResult.CellFormatting += FormatBinaryValue;
            grdResult.RowTemplate.HeaderCell = new ResultRowHeader();
            
        }
        private void BindResults(DataTable table)
        {
            grdResult.Columns.Clear();
            foreach (DataColumn field in table.Columns)
            {
                DataGridViewColumn column;
                if (field.DataType == typeof(bool))
                    column = new DataGridViewCheckBoxColumn();
                else
                    column = new DataGridViewTextBoxColumn();

                column.Name = field.ColumnName;
                column.HeaderText = field.Caption;
                column.DataPropertyName = field.ColumnName;
                column.ValueType = field.DataType;
                column.SortMode = DataGridViewColumnSortMode.Automatic;
                if (field.DataType == typeof(byte[]))
                    column.DefaultCellStyle.NullValue = "NULL";
                grdResult.Columns.Add(column);
            }
            grdResult.DataSource = table;
        }

        private static void FormatBinaryValue(object sender, DataGridViewCellFormattingEventArgs e)
        {
            object value = e.Value;
            var grid = (DataGridView)sender;
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            var column = grid.Columns[e.ColumnIndex];
            if (column.ValueType == typeof(byte[]))
            {
                // Some WinForms binding implementations omit array-valued properties.
                var row = grid.Rows[e.RowIndex].DataBoundItem as DataRowView;
                if (row != null) value = row[column.DataPropertyName];
                if (value == null || value == DBNull.Value)
                {
                    e.Value = "NULL";
                    e.FormattingApplied = true;
                    return;
                }
            }
            var bytes = value as byte[];
            if (bytes == null) return;

            const int previewLength = 64;
            int length = Math.Min(bytes.Length, previewLength);
            string hex = BitConverter.ToString(bytes, 0, length).Replace("-", "");
            e.Value = "0x" + hex;
            if (length < bytes.Length)
                e.Value = e.Value + "… (" + bytes.Length + " bytes)";
            e.FormattingApplied = true;
        }

        // A rebind can replace row instances during a theme or handle change.
        // Resolve the label from the displayed position whenever WinForms asks for it.
        private sealed class ResultRowHeader : DataGridViewRowHeaderCell
        {
            protected override object GetValue(int rowIndex)
            {
                return rowIndex >= 0 ? rowIndex.ToString() : base.GetValue(rowIndex);
            }

            protected override void Paint(Graphics graphics, Rectangle clipBounds, Rectangle cellBounds,
                int rowIndex, DataGridViewElementStates state, object value, object formattedValue,
                string errorText, DataGridViewCellStyle style, DataGridViewAdvancedBorderStyle border,
                DataGridViewPaintParts parts)
            {
                base.Paint(graphics, clipBounds, cellBounds, rowIndex, state, value, null,
                    errorText, style, border, parts);
                if (rowIndex < 0 || (parts & DataGridViewPaintParts.ContentForeground) == 0) return;
                bool selected = (state & DataGridViewElementStates.Selected) != 0;
                var color = selected ? style.SelectionForeColor : style.ForeColor;
                var bounds = Rectangle.Inflate(cellBounds, -4, -1);
                TextRenderer.DrawText(graphics, rowIndex.ToString(), style.Font, bounds, color,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                    TextFormatFlags.NoPadding | TextFormatFlags.PreserveGraphicsClipping);
            }
        }

        private void AdjustResizeColumnRow()
        {
            //grdResult.AutoResizeColumns(DataGridViewAutoSizeColumnsMode.AllCells);
            grdResult.AutoResizeColumns(DataGridViewAutoSizeColumnsMode.DisplayedCells);
            grdResult.AutoResizeRowHeadersWidth(DataGridViewRowHeadersWidthSizeMode.AutoSizeToAllHeaders);
        }

        public IDBConnect LinkedDBConnect { get; private set; }

        private ISQLExecutor _exec = null;
        private void SetConnect(IDBConnect connect, ISQLExecutor sqlExecutor)
        {
            if (_exec == null)
            {
                _exec = sqlExecutor;
            }
            LinkedDBConnect = connect;
            lblConnect.Text = connect.Title;
            lblAccount.Text = connect.Account;
            lblElapsed.Text = "";
            btnStop.Enabled = false;
        }

        public void SetError(string message)
        {
            if (string.IsNullOrEmpty(message))
            {
                lblError.Visible = false;
                tspMain.Visible = true;
                tclSqlResult.Visible = true;
            }
            else
            {
                lblError.Visible = true;
                tspMain.Visible = false;
                tclSqlResult.Visible = false;
            }
            lblError.Text = message;
        }

        public void Execute(string sql)
        {

            if (!_exec.CanExecute())
            {
                MessageBox.Show("트랜잭션 상태에 있거나 종료하지 않은 작업이 있습니다.");
                return;
            }

            btnStop.Enabled = true;

            var startPoint = DateTime.Now;
            grdResult.DataSource = null;
            txtMsg.Clear();

            _exec.Execute(sql, (err, dt) =>
            {
                var elapsed = (DateTime.Now - startPoint).ToString("c");
                if (err == null)
                {
                    this.Invoke(new Action(delegate
                    {
                        try
                        {
                            btnStop.Enabled = _exec.CanStop();
                            txtMsg.AppendText("return " + dt.Rows.Count + " rows");
                            lblElapsed.Text = elapsed;
                            BindResults(dt);

                            tclSqlResult.SelectTab(1);
                            AdjustResizeColumnRow();
                        }
                        catch (Exception ex1)
                        {
                            MessageBox.Show(ex1.Message);
                        }
                    }));
                }
                else
                {
                    this.Invoke(new Action(delegate
                    {
                        btnStop.Enabled = _exec.CanStop();
                        string errMsg = "";
                        if (err is System.Data.SqlClient.SqlException)
                            errMsg = err.Message ;
                        else
                            errMsg = err.Message + "\n" + err.GetType().Name + "\n" + err.StackTrace;
                        txtMsg.AppendText(errMsg);
                        lblElapsed.Text = elapsed;
                        //tabMsg.Show();
                        tclSqlResult.SelectTab(0);
                    }));
                }

            });
        }
    }
}
