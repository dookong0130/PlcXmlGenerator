using System;
using System.Collections.Generic;
using System.Data;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PlcXmlGenerator
{
    /// <summary>파일과 시트 선택, 변환 및 저장 흐름을 관리한다.</summary>
    public partial class MainForm : Form
    {
        private List<DataTable> tables;
        private XmlGenerator result;
        private bool resizeDuplicatesPending;

        /// <summary>메인 화면을 초기화한다.</summary>
        public MainForm()
        {
            InitializeComponent();
        }

        /// <summary>sender는 열기 버튼, e는 클릭 정보이다. 파일을 읽고 첫 시트를 선택한다.</summary>
        private async void OpenClick(object sender, EventArgs e)
        {
            string path;
            using (var dialog = new OpenFileDialog())
            {
                // 사무실 환경의 COM 컨텍스트 경고를 줄이기 위해 기존 방식의 선택창을 사용한다.
                dialog.AutoUpgradeEnabled = false;
                dialog.Filter = "주소표 (*.xls, *.xlsx, *.csv)|*.xls;*.xlsx;*.csv|" +
                    "Excel (*.xls, *.xlsx)|*.xls;*.xlsx|CSV (*.csv)|*.csv";

                if(dialog.ShowDialog(this) != DialogResult.OK)
                {

                    return;
                }

                path = dialog.FileName;
            }

            // 선택창을 해제한 뒤 경로만 비동기 파일 처리에 전달한다.
            await OpenFileAsync(path);
        }

        /// <summary>이전 오류를 지우고 선택한 파일의 첫 시트를 표시한다.</summary>
        /// <param name="path">사용자가 열기로 확정한 주소표 파일 경로</param>
        private async Task OpenFileAsync(string path)
        {
            errors.Clear();
            tabs.SelectedTab = sourcePage;
            await RunAsync("파일 읽는 중", async () =>
            {
                var loaded = await Task.Run(() => Workbook.Read(path));
                if (loaded.Count == 0)
                {
                    throw new InvalidOperationException("시트가 없습니다.");
                }
                sheets.Items.Clear();
                tables = loaded;
                foreach (DataTable table in tables)
                {
                    sheets.Items.Add(table.TableName);
                }
                fileLabel.Text = path;
                sheets.Enabled = true;
                sheets.SelectedIndex = 0;
            });
        }

        /// <summary>sender는 메인 폼, e는 키 입력 정보이다. Ctrl+V로 교체 붙여넣기를 실행한다.</summary>
        private void MainFormKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyData == (Keys.Control | Keys.V))
            {
                e.SuppressKeyPress = true;
                pasteButton.PerformClick();
            }
        }

        /// <summary>sender는 교체 또는 추가 버튼, e는 클릭 정보이다. UI 스레드에서만 클립보드를 읽는다.</summary>
        private async void PasteClick(object sender, EventArgs e)
        {
            bool append = sender == appendButton;
            await RunAsync(append ? "추가 붙여넣기" : "붙여넣기",
                () => PasteAsync(Clipboard.GetText(TextDataFormat.UnicodeText), append));
        }

        /// <summary>복사한 범위를 검증한 뒤 현재 표를 교체하거나 선택한 시트에 추가한다.</summary>
        /// <param name="text">엑셀에서 복사한 탭 구분 텍스트</param>
        /// <param name="append">기존 시트 끝에 이어 붙이는 경우 true</param>
        private async Task PasteAsync(string text, bool append)
        {
            int index = sheets.SelectedIndex;
            DataTable current = append && index >= 0 ? tables[index] : null;
            var pasted = await Task.Run(() => Workbook.ReadPaste(text, current));
            if (current == null)
            {
                sheets.Items.Clear();
                tables = new List<DataTable> { pasted };
                sheets.Items.Add(pasted.TableName);
                fileLabel.Text = "엑셀 붙여넣기  |  13열·14열 지원";
                sheets.Enabled = true;
                sheets.SelectedIndex = 0;
            }
            else
            {
                tables[index] = pasted;
                ShowSheet(pasted);
            }
        }

        /// <summary>sender는 시트 선택 상자, e는 선택 변경 정보이다. 이전 결과를 해제하고 선택 시트를 표시한다.</summary>
        private void SheetChanged(object sender, EventArgs e)
        {
            if (sheets.SelectedIndex < 0)
            {
                return;
            }
            ShowSheet(tables[sheets.SelectedIndex]);
        }

        /// <summary>table을 원본 표에 연결하고 이전 XML과 오류를 초기화한다.</summary>
        private void ShowSheet(DataTable table)
        {
            ClearResult();
            // 양식이 다른 시트나 헤더가 없는 파일로 전환할 때 이전 열 바인딩을 제거한다.
            grid.DataSource = null;
            grid.DataSource = table;
            // 파일을 읽는 동안 상위 도구 모음이 비활성화되므로 버튼 상태로 데이터 유무를 판단하지 않는다.
            bool hasData = table.Rows.Count > 0;
            generateButton.Enabled = hasData;
            tabs.SelectedTab = sourcePage;
            ResizeColumns(grid);
            grid.ClearSelection();
            status.Text = table.Columns.Count > 0 ? "  데이터 " + table.Rows.Count + "행"
                : "  E열 태그와 H열 START(기존 양식 G열) 헤더가 없습니다.";
        }

        /// <summary>중복·제외 내역 전체와 원본의 긴 이름을 기준으로 열 너비를 한 번 맞춘다.</summary>
        /// <param name="view">데이터가 연결된 원본 표 또는 중복·제외 내역 표</param>
        private void ResizeColumns(DataGridView view)
        {
            if(view.Columns.Count == 0)
            {

                return;
            }

            // 원본 표는 데이터가 많을 수 있어 태그 열에만 전체 행 측정을 적용한다.
            view.AutoResizeColumns(view == duplicateGrid
                ? DataGridViewAutoSizeColumnsMode.AllCells
                : DataGridViewAutoSizeColumnsMode.DisplayedCells);

            foreach(DataGridViewColumn column in view.Columns)
            {
                if(view == grid && (column.DataPropertyName == "E 태그" ||
                    column.DataPropertyName.EndsWith(" OPC Tag", StringComparison.Ordinal)))
                {
                    view.AutoResizeColumn(column.Index, DataGridViewAutoSizeColumnMode.AllCells);
                }

                // 열 너비는 사용자가 직접 줄일 수 있고, 긴 내용은 행 높이를 늘려 표시한다.
                column.Width += 12;
                column.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            }
        }

        /// <summary>sender는 중복·제외 내역 표, e는 표시 상태 변경 정보이다. 새 결과를 처음 표시할 때만 너비를 맞춘다.</summary>
        private void DuplicateGridVisibleChanged(object sender, EventArgs e)
        {
            ResizeDuplicatesIfVisible();
        }

        /// <summary>숨겨진 탭에서는 셀 크기를 측정할 수 없으므로 표가 보일 때까지 기다린다.</summary>
        private void ResizeDuplicatesIfVisible()
        {
            if(resizeDuplicatesPending && duplicateGrid.Visible && duplicateGrid.Columns.Count > 0)
            {
                ResizeColumns(duplicateGrid);
                resizeDuplicatesPending = false;
            }

        }

        /// <summary>sender는 원본 표 또는 탭, e는 선택 변경 정보이다. 원본 행 선택 시에만 삭제를 허용한다.</summary>
        private void UpdateDeleteButton(object sender, EventArgs e)
        {
            deleteButton.Enabled = tabs.SelectedTab == sourcePage &&
                grid.Rows.GetRowCount(DataGridViewElementStates.Selected) > 0;
        }

        /// <summary>sender는 원본 표, e는 키 입력 정보이다. Delete 키를 버튼과 같은 확인 절차로 처리한다.</summary>
        private void GridKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyData == Keys.Delete)
            {
                e.SuppressKeyPress = true;
                deleteButton.PerformClick();
            }
        }

        /// <summary>sender는 삭제 버튼, e는 클릭 정보이다. 확인 후 선택한 행을 현재 시트에서만 제거한다.</summary>
        private void DeleteClick(object sender, EventArgs e)
        {
            // 정렬된 화면의 행 인덱스와 실제 데이터 순서가 다를 수 있어 연결된 행을 먼저 확보한다.
            var selected = new List<DataRow>();
            foreach (DataGridViewRow item in grid.SelectedRows)
            {
                var view = item.DataBoundItem as DataRowView;
                if (view != null)
                {
                    selected.Add(view.Row);
                }
            }
            if (selected.Count == 0)
            {
                return;
            }

            string message = string.Format("현재 시트에서 선택한 {0:N0}개 행을 삭제할까요?\r\n원본 파일은 변경되지 않습니다.", selected.Count);
            if (MessageBox.Show(this, message, "선택 행 삭제", MessageBoxButtons.YesNo,
                MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            {
                return;
            }

            var table = tables[sheets.SelectedIndex];
            ClearResult();
            if (selected.Count == table.Rows.Count)
            {
                table.Clear();
            }
            else
            {
                foreach (DataRow row in selected)
                {
                    table.Rows.Remove(row);
                }
            }
            grid.ClearSelection();
            generateButton.Enabled = table.Rows.Count > 0;
            status.Text = string.Format("  {0:N0}행 삭제    남은 데이터 {1:N0}행", selected.Count, table.Rows.Count);
        }

        /// <summary>기존 미리보기와 저장 대상을 함께 초기화한다.</summary>
        private void ClearResult()
        {
            result = null;
            preview.Clear();
            errors.Clear();
            resizeDuplicatesPending = false;
            duplicateGrid.DataSource = null;
            duplicatePage.Text = "중복·제외 내역";
            saveButton.Enabled = false;
        }

        /// <summary>sender는 재할당 옵션, e는 변경 정보이다. 이전 설정으로 생성한 결과의 저장을 막는다.</summary>
        private void ReassignChanged(object sender, EventArgs e)
        {
            if(result != null)
            {
                ClearResult();
                tabs.SelectedTab = sourcePage;
            }

            status.Text = reassignCheck.Checked
                ? "  일반 Word·Bit 주소를 재할당합니다. 실제 사용 전 변경 주소를 확인하세요."
                : "  중복 주소 자동 재할당 해제";
        }

        /// <summary>sender는 생성 버튼, e는 클릭 정보이다. 선택 시트의 검증 결과 또는 XML을 표시한다.</summary>
        private async void GenerateClick(object sender, EventArgs e)
        {
            ClearResult();
            var table = tables[sheets.SelectedIndex];
            bool reassign = reassignCheck.Checked;
            await RunAsync("검증 및 XML 생성 중", async () =>
            {
                result = await Task.Run(() => new XmlGenerator(table, reassign));
                int warningCount = result.Warnings.Rows.Count;

                if(warningCount > 0)
                {
                    duplicateGrid.DataSource = result.Warnings;
                    resizeDuplicatesPending = true;
                    ResizeDuplicatesIfVisible();
                    duplicatePage.Text = string.Format("중복·제외 내역 ({0:N0})", warningCount);
                }

                if(result.Errors.Count > 0)
                {
                    errors.Lines = result.Errors.ToArray();
                    tabs.SelectedTab = errorPage;
                    status.Text = string.Format("  오류 {0}건    중복·제외 내역 {1}건", result.Errors.Count, warningCount);

                    return;
                }

                preview.Text = result.Xml;
                tabs.SelectedTab = previewPage;
                saveButton.Enabled = true;
                status.Text = "  " + result.Summary;
            });
        }

        /// <summary>sender는 저장 버튼, e는 클릭 정보이다. 선택 경로로 XML을 내보낸다.</summary>
        private async void SaveClick(object sender, EventArgs e)
        {
            string path;
            using (var dialog = new SaveFileDialog())
            {
                // 열기와 동일하게 기존 방식의 저장창을 사용하고 저장 작업 전에 해제한다.
                dialog.AutoUpgradeEnabled = false;
                dialog.Filter = "XML (*.xml)|*.xml";
                dialog.DefaultExt = "xml";

                if(dialog.ShowDialog(this) != DialogResult.OK)
                {

                    return;
                }

                path = dialog.FileName;
            }

            if(!path.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show(this, "확장자가 .xml인 파일을 지정하세요.");

                return;
            }

            await RunAsync("저장 중", async () =>
            {
                await Task.Run(() => result.Save(path));
                status.Text = "  저장 완료    " + result.Summary;
            });
        }

        /// <summary>message를 표시하고 action을 실행하는 동안 중복 요청을 차단한다.</summary>
        private async Task RunAsync(string message, Func<Task> action)
        {
            bar.Enabled = false;
            status.Text = "  " + message;
            try
            {
                await action();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.WriteLine(ex);
                errors.Text = ex.Message;
                tabs.SelectedTab = errorPage;
                status.Text = "  " + message + " 오류";
            }
            finally
            {
                bar.Enabled = true;
            }
        }

        /// <summary>e는 종료 요청 정보이다. 파일 처리 도중 폼이 해제되지 않도록 한다.</summary>
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (!bar.Enabled && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
            }
        }
    }
}
