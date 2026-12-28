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

        /// <summary>table에서 변환 행을 만들고 모든 검증 실패를 errors에 누적한다.</summary>
        public static List<MapRow> Validate(DataTable table, List<string> errors)
        {
            var rows = new List<MapRow>();
            var tags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var blocks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var groups = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string pioDevice = null;
            foreach (DataRow data in table.Rows)
            {
                var row = new MapRow
                {
                    Line = (string)data[0],
                    Area = ((string)data[4]).ToUpperInvariant(),
                    Tag = (string)data[5],
                    Device = (string)data[6]
                };
                rows.Add(row);
                CheckFields(data, row, errors);
                if (!tags.Add(row.Tag))
                {
                    errors.Add(row.Error("중복 태그"));
                }

                if (row.Tag.StartsWith("PIO_", StringComparison.OrdinalIgnoreCase))
                {
                    row.Group = "PIO_BLOCK_ITEMGROUP";
                    if (pioDevice != null)
                    {
                        if (!pioDevice.Equals(row.Device, StringComparison.OrdinalIgnoreCase))
                        {
                            errors.Add(row.Error("PIO 영역 혼합 (" + pioDevice + ", " + row.Device + ")"));
                        }
                        // 이후 PIO 행은 최초 행의 Block과 그룹을 공유한다.
                        continue;
                    }
                    pioDevice = row.Device;
                }
                else if (row.Area.Length > 0 && row.Tag.IndexOf("_LIST", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (row.Area != "ALARM" && row.Area != "RMS")
                    {
                        errors.Add(row.Error("미정의 LIST Area " + row.Area));
                    }
                    row.Group = row.Area + "_BLOCK_ITEMGROUP";
                    if (row.Length > (row.Area == "ALARM" ? 62499 : 999999))
                    {
                        errors.Add(row.Error("LIST 순번이 6자리를 초과합니다."));
                    }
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
            if (rows.Count == 0)
            {
                errors.Add("E열 태그와 G열 START 헤더 아래에 데이터가 필요합니다.");
            }
            return rows;
        }

        /// <summary>data의 필수 열과 주소를 검사해 row에 반영하고 오류는 errors에 기록한다.</summary>
        private static void CheckFields(DataRow data, MapRow row, List<string> errors)
        {
            if (row.Tag.Length == 0 || row.Device.Length == 0)
            {
                errors.Add(row.Error("E 태그와 F 영역은 필수입니다."));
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

            bool start = int.TryParse((string)data[7], NumberStyles.None, CultureInfo.InvariantCulture, out row.Start);
            bool end = int.TryParse((string)data[8], NumberStyles.None, CultureInfo.InvariantCulture, out row.End);
            bool length = int.TryParse((string)data[9], NumberStyles.None, CultureInfo.InvariantCulture, out row.Length);
            if (!start || row.Start > 999999)
            {
                errors.Add(row.Error("G START는 0~999999 정수여야 합니다."));
            }
            if (!end)
            {
                errors.Add(row.Error("H END는 0 이상의 정수여야 합니다."));
            }
            if (!length || row.Length < 1)
            {
                errors.Add(row.Error("I Length는 양의 정수여야 합니다."));
            }
            if (start && end && length && (long)row.End - row.Start + 1 != row.Length)
            {
                errors.Add(row.Error("END - START + 1과 Length 불일치"));
            }

            string kind = ((string)data[10]).ToUpperInvariant();
            row.Bit = kind == "BIT";
            if (!row.Bit && kind != "WORD")
            {
                errors.Add(row.Error("J Type은 Word 또는 Bit여야 합니다."));
            }
            if (!Types.TryGetValue(((string)data[13]).ToUpperInvariant(), out row.Representation))
            {
                errors.Add(row.Error("M Type은 DEC, ASCII 또는 BOOL이어야 합니다."));
            }
            if (row.Bit || row.Tag.StartsWith("PIO_", StringComparison.OrdinalIgnoreCase))
            {
                string index = (string)data[11];
                if (index.Length != 1 || !int.TryParse(index, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out row.Index))
                {
                    errors.Add(row.Error("K Index는 16진수 한 자리(0~F)여야 합니다."));
                }
            }
        }
    }
}
