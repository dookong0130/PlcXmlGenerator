using ExcelDataReader;
using Microsoft.VisualBasic.FileIO;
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
        private const int FirstDataLine = 6;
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

        /// <summary>헤더 없는 엑셀 복사 범위를 새 표로 읽어 정상 입력일 때만 교체할 수 있게 한다.</summary>
        /// <param name="text">탭으로 열을 구분한 클립보드 문자열</param>
        /// <param name="current">이어 붙일 원본 시트. 교체할 때는 null</param>
        /// <returns>기존 행과 추가 행을 원본 순서대로 담은 14열 양식의 표</returns>
        public static DataTable ReadPaste(string text, DataTable current)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                throw new InvalidDataException("엑셀에서 헤더를 제외한 A~M(13열) 또는 A~N(14열)을 복사하세요.");
            }

            var table = new DataTable(current == null ? "붙여넣기" : current.TableName);
            AddColumns(table, true);
            int line = FirstDataLine - 1;
            if (current != null)
            {
                foreach (DataRow row in current.Rows)
                {
                    // 구형 파일에 추가할 때는 빈 SV_PV 열을 끼워 기존 주소 열의 위치를 맞춘다.
                    var values = new List<object>(row.ItemArray);
                    if (values.Count == Columns.Length - 1)
                    {
                        values.Insert(6, string.Empty);
                    }
                    table.Rows.Add(values.ToArray());
                    line = int.Parse((string)row[0], CultureInfo.InvariantCulture);

                    // 파일에 붙여넣을 때 기존 행의 실제 파일 위치를 유지한다.
                    if(current.ExtendedProperties.ContainsKey(row[0]))
                    {
                        table.ExtendedProperties[row[0]] = current.ExtendedProperties[row[0]];
                    }

                }
            }

            int previousCount = table.Rows.Count;
            using (var parser = new TextFieldParser(new StringReader(text)))
            {
                // 엑셀이 따옴표로 묶은 셀 내부의 탭과 줄바꿈은 구분자로 쓰지 않는다.
                parser.SetDelimiters("\t");
                parser.HasFieldsEnclosedInQuotes = true;
                parser.TrimWhiteSpace = false;
                int record = 0;
                while (!parser.EndOfData)
                {
                    record++;
                    string[] fields;
                    try
                    {
                        fields = parser.ReadFields();
                    }
                    catch (MalformedLineException ex)
                    {
                        throw new InvalidDataException("붙여넣기 " + record + "행의 따옴표 형식을 확인하세요.", ex);
                    }
                    if (fields == null || fields.All(string.IsNullOrWhiteSpace))
                    {
                        continue;
                    }
                    // 기존 A~M 양식은 태그 뒤에 빈 SV_PV를 넣어 두 양식을 같은 표에 이어 붙인다.
                    if (fields.Length == Columns.Length - 2)
                    {
                        var legacy = new List<string>(fields);
                        legacy.Insert(5, string.Empty);
                        fields = legacy.ToArray();
                    }
                    else if (fields.Length != Columns.Length - 1)
                    {
                        throw new InvalidDataException(string.Format(
                            "붙여넣기 {0}행이 {1}열입니다. 헤더를 제외한 A~M(13열) 또는 A~N(14열)을 복사하세요.", record, fields.Length));
                    }
                    if (fields[4].Trim() == "태그" && fields[7].Trim().Equals("START", StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidDataException("헤더를 제외하고 데이터 행만 복사하세요.");
                    }

                    var cells = new string[Columns.Length];
                    line++;
                    cells[0] = line.ToString(CultureInfo.InvariantCulture);
                    for (int i = 0; i < fields.Length; i++)
                    {
                        cells[i + 1] = fields[i].Trim();
                    }
                    table.Rows.Add(cells);
                }
            }
            if (table.Rows.Count == previousCount)
            {
                throw new InvalidDataException("붙여넣을 데이터가 없습니다.");
            }
            return table;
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

                        if(cells.Skip(1).Any(value => value.Length > 0))
                        {
                            int line = FirstDataLine + table.Rows.Count;
                            cells[0] = line.ToString(CultureInfo.InvariantCulture);

                            // 화면 번호와 다른 실제 파일 행은 검증 오류에서 함께 안내한다.
                            if(line != reader.Depth + 1)
                            {
                                table.ExtendedProperties[cells[0]] = reader.Depth + 1;
                            }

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
        public int? FileLine;
        public bool IsPolling;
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
            string location = FileLine.HasValue ? " (파일 " + FileLine.Value + "행)" : string.Empty;

            return Line + "행" + location + " [" + Tag + "] " + reason;
        }
    }
}
