using ExcelDataReader;
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace PlcXmlGenerator
{
    /// <summary>시트별 원본 행과 양식별 열을 보관한다.</summary>
    internal sealed class Workbook
    {
        private static readonly string[] Columns =
        {
            "행", "A 데이터 수집유형", "B 대상설비종류", "C 방향", "D Area", "E 태그",
            "F SV_PV", "G 영역", "H START", "I END", "J Length", "K Type", "L Index", "M OPC Tag", "N Type"
        };

        /// <summary>table에 원본 열 번호를 유지하며 hasSvPv에 맞는 열을 구성한다.</summary>
        private static void AddColumns(DataTable table, bool hasSvPv)
        {
            for (int i = 0; i < Columns.Length; i++)
            {
                if (!hasSvPv && i == 6)
                {
                    continue;
                }
                string name = Columns[i];
                if (!hasSvPv && i > 6)
                {
                    // 기존 양식은 SV_PV가 없어 영역부터 한 열씩 앞선다.
                    name = (char)(name[0] - 1) + name.Substring(1);
                }
                table.Columns.Add(name);
            }
        }

        /// <summary>파일 스트림에 맞는 Excel 또는 CSV 판독기를 반환한다.</summary>
        /// <param name="stream">열린 원본 파일 스트림</param>
        /// <param name="isCsv">CSV 형식으로 읽을지 여부</param>
        private static IExcelDataReader CreateReader(Stream stream, bool isCsv)
        {
            if (!isCsv)
            {
                return ExcelReaderFactory.CreateReader(stream);
            }

            // UTF-8로 해석되지 않는 한국어 Excel CSV는 Windows 한글 코드 페이지로 읽는다.
            return ExcelReaderFactory.CreateCsvReader(stream, new ExcelReaderConfiguration
            {
                FallbackEncoding = Encoding.GetEncoding(949),
                AutodetectSeparators = new[] { ',' }
            });
        }

        /// <summary>path에서 엑셀의 모든 시트 또는 CSV 한 개를 읽고 파일 잠금을 해제한다.</summary>
        public static List<DataTable> Read(string path)
        {
            bool isCsv = string.Equals(Path.GetExtension(path), ".csv", StringComparison.OrdinalIgnoreCase);
            var sheets = new List<DataTable>();
            using (var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var reader = CreateReader(stream, isCsv))
            {
                do
                {
                    var table = new DataTable(isCsv ? Path.GetFileName(path) : reader.Name);
                    bool found = false;
                    while (reader.Read())
                    {
                        var cells = new string[found ? table.Columns.Count : Columns.Length];
                        cells[0] = (reader.Depth + 1).ToString(CultureInfo.InvariantCulture);
                        for (int i = 1; i < cells.Length; i++)
                        {
                            cells[i] = i <= reader.FieldCount
                                ? Convert.ToString(reader.GetValue(i - 1), CultureInfo.InvariantCulture).Trim()
                                : string.Empty;
                        }

                        if (!found)
                        {
                            bool hasSvPv = cells[6].Equals("SV_PV", StringComparison.OrdinalIgnoreCase);
                            int startColumn = hasSvPv ? 8 : 7;
                            found = cells[5] == "태그" && cells[startColumn].Equals("START", StringComparison.OrdinalIgnoreCase);
                            if (found)
                            {
                                AddColumns(table, hasSvPv);
                            }
                            continue;
                        }

                        if (cells.Skip(1).Any(value => value.Length > 0))
                        {
                            table.Rows.Add(cells);
                        }
                    }

                    if (!found)
                    {
                        table.TableName += " (헤더 없음)";
                    }
                    sheets.Add(table);
                }
                while (reader.NextResult());
            }
            return sheets;
        }
    }

    /// <summary>검증된 주소와 변환에 필요한 열을 연결한다.</summary>
    internal sealed class MapRow
    {
        public string Line;
        public string Area;
        public string ListPrefix;
        public string Tag;
        public string Device;
        public int Start;
        public int End;
        public int Length;
        public int Index;
        public bool Bit;
        public string Representation;
        public string Group;
        public bool IsPio => Tag.StartsWith("PIO_", StringComparison.OrdinalIgnoreCase);
        public string Block => IsPio ? "PIO_LIST_BLOCK" : Tag + "_BLOCK";

        /// <summary>reason을 현재 행 번호와 태그가 포함된 오류로 반환한다.</summary>
        public string Error(string reason)
        {
            return Line + "행 [" + Tag + "] " + reason;
        }
    }
}
