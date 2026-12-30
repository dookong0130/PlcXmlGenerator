using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Xml;

namespace PlcXmlGenerator
{
    /// <summary>원본 열을 검사하고 변환 종류를 구분한다.</summary>
    internal static class Validator
    {
        private static readonly Dictionary<string, string> Types = new Dictionary<string, string>
        {
            { "DEC", "I" }, { "ASCII", "A" }, { "BOOL", "BIT" }
        };

        /// <summary>table에서 변환 행을 만들고 오류는 errors에, 중복 경고는 duplicates에 기록한다.</summary>
        public static List<MapRow> Validate(DataTable table, List<string> errors, DuplicateFilter duplicates)
        {
            var rows = new List<MapRow>();
            var blocks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var groups = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            // SV_PV는 표시 전용이며 영역부터 마지막 Type까지의 위치만 바뀐다.
            int shift = table.Columns.Contains("F SV_PV") ? 1 : 0;
            duplicates.PrepareAddresses(table, shift);
            string pioDevice = null;
            foreach (DataRow data in table.Rows)
            {
                var row = new MapRow
                {
                    Line = (string)data[0],
                    FileLine = table.ExtendedProperties[data[0]] as int?,
                    IsPolling = string.Equals((string)data[1], "POLLING", StringComparison.OrdinalIgnoreCase),
                    Area = ((string)data[4]).ToUpperInvariant(),
                    Tag = (string)data[5],
                    Device = (string)data[6 + shift]
                };

                // Reserve를 포함한 태그는 원본에만 남기고 필수값 검사와 주소 점유 전에 제외한다.

                if(row.Tag.IndexOf("Reserve", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }

                int errorCount = errors.Count;
                CheckFields(data, row, errors, shift);
                if (row.IsPio)
                {
                    row.Group = "PIO_BLOCK_ITEMGROUP";
                }
                else if (row.Area.Length > 0 && row.Tag.IndexOf("_LIST", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    row.ListPrefix = GetListPrefix(row);
                    if (row.ListPrefix.Length == 0)
                    {
                        errors.Add(row.Error("혼합 Area의 LIST 태그는 첫 밑줄 앞에 이름이 필요합니다."));
                    }
                    row.Group = row.ListPrefix + "_BLOCK_ITEMGROUP";
                    // 그룹 선언과 참조에 사용하는 이름의 XML 문자 유효성을 확인한다.
                    try
                    {
                        XmlConvert.VerifyXmlChars(row.ListPrefix);
                    }
                    catch (XmlException ex)
                    {
                        errors.Add(row.Error("D Area " + ex.Message));
                    }
                    if (row.Length > 999999)
                    {
                        errors.Add(row.Error("LIST 순번이 6자리를 초과합니다."));
                    }
                }

                if (row.IsPio && pioDevice != null && !pioDevice.Equals(row.Device, StringComparison.OrdinalIgnoreCase))
                {
                    errors.Add(row.Error("PIO 영역 혼합 (" + pioDevice + ", " + row.Device + ")"));
                }

                // 입력 오류가 있는 행은 다른 행의 주소나 태그를 점유하지 않는다.
                if(errors.Count != errorCount || !duplicates.Accept(row, errors))
                {
                    continue;
                }

                rows.Add(row);
                if (row.IsPio)
                {
                    if (pioDevice != null)
                    {
                        continue;
                    }
                    pioDevice = row.Device;
                }

                if (!blocks.Add(row.Block))
                {
                    errors.Add(row.Error("중복 Block " + row.Block));
                }
                if (row.Group != null && !groups.Add(row.Group))
                {
                    errors.Add(row.Error("중복 ItemGroup " + row.Group));
                }
            }
            if (table.Rows.Count == 0)
            {
                errors.Add("E열 태그와 H열 START(기존 양식 G열) 헤더 아래에 데이터가 필요합니다.");
            }
            else if (rows.Count == 0 && errors.Count == 0)
            {
                errors.Add("Reserve 태그를 제외하면 XML로 생성할 데이터가 없습니다.");
            }
            return rows;
        }

        /// <summary>row의 Area가 A(B) 형식이면 태그 첫 부분을, 아니면 기존 Area를 그룹 및 Item 접두어로 반환한다.</summary>
        private static string GetListPrefix(MapRow row)
        {
            int open = row.Area.IndexOf('(');
            int close = row.Area.LastIndexOf(')');
            if (open > 0 && close > open + 1)
            {
                // LIST 판정에서 _LIST 포함 여부를 확인했으므로 밑줄이 반드시 존재한다.
                return row.Tag.Substring(0, row.Tag.IndexOf('_')).Trim().ToUpperInvariant();
            }
            return row.Area;
        }

        /// <summary>data의 필수 열과 주소를 검사해 row에 반영하고 오류는 errors에 기록한다. shift는 SV_PV로 인한 열 이동량이다.</summary>
        private static void CheckFields(DataRow data, MapRow row, List<string> errors, int shift)
        {
            if (row.Tag.Length == 0 || row.Device.Length == 0)
            {
                errors.Add(row.Error("E 태그와 " + data.Table.Columns[6 + shift].ColumnName + "은 필수입니다."));
            }
            try
            {
                XmlConvert.VerifyXmlChars(row.Tag);
                XmlConvert.VerifyXmlChars(row.Device);
            }
            catch (XmlException ex)
            {
                errors.Add(row.Error(ex.Message));
            }

            bool start = int.TryParse((string)data[7 + shift], NumberStyles.None, CultureInfo.InvariantCulture, out row.Start);
            bool end = int.TryParse((string)data[8 + shift], NumberStyles.None, CultureInfo.InvariantCulture, out row.End);
            bool length = int.TryParse((string)data[9 + shift], NumberStyles.None, CultureInfo.InvariantCulture, out row.Length);
            if (!start || row.Start > 999999)
            {
                errors.Add(row.Error(data.Table.Columns[7 + shift].ColumnName + "는 0~999999 정수여야 합니다."));
            }
            if (!end)
            {
                errors.Add(row.Error(data.Table.Columns[8 + shift].ColumnName + "는 0 이상의 정수여야 합니다."));
            }
            if (!length || row.Length < 1)
            {
                errors.Add(row.Error(data.Table.Columns[9 + shift].ColumnName + "는 양의 정수여야 합니다."));
            }
            if (start && end && length && (long)row.End - row.Start + 1 != row.Length)
            {
                errors.Add(row.Error("END - START + 1과 Length 불일치"));
            }

            string kind = ((string)data[10 + shift]).ToUpperInvariant();
            row.Bit = kind == "BIT";
            if (!row.Bit && kind != "WORD")
            {
                errors.Add(row.Error(data.Table.Columns[10 + shift].ColumnName + "은 Word 또는 Bit여야 합니다."));
            }
            if (!Types.TryGetValue(((string)data[13 + shift]).ToUpperInvariant(), out row.Representation))
            {
                errors.Add(row.Error(data.Table.Columns[13 + shift].ColumnName + "은 DEC, ASCII 또는 BOOL이어야 합니다."));
            }
            if (row.Bit || row.IsPio)
            {
                string index = (string)data[11 + shift];
                if (index.Length != 1 || !int.TryParse(index, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out row.Index))
                {
                    errors.Add(row.Error(data.Table.Columns[11 + shift].ColumnName + "는 16진수 한 자리(0~F)여야 합니다."));
                }
            }
        }
    }
}
