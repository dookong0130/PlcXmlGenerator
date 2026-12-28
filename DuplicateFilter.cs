using System;
using System.Collections.Generic;
using System.Data;

namespace PlcXmlGenerator
{
    /// <summary>XML에 채택한 원본 행만 태그와 영역별 주소 범위에 등록한다.</summary>
    internal sealed class DuplicateFilter
    {
        private readonly Dictionary<string, MapRow> tags =
            new Dictionary<string, MapRow>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, List<MapRow>> devices =
            new Dictionary<string, List<MapRow>>(StringComparer.OrdinalIgnoreCase);

        public DataTable Warnings { get; } = new DataTable();

        /// <summary>중복 내역 탭에 표시할 제외 행과 기준 행의 열을 준비한다.</summary>
        public DuplicateFilter()
        {
            Warnings.Columns.Add("제외 사유");
            Warnings.Columns.Add("제외 행", typeof(int));
            Warnings.Columns.Add("제외 태그");
            Warnings.Columns.Add("제외 주소");
            Warnings.Columns.Add("기준 행", typeof(int));
            Warnings.Columns.Add("기준 태그");
            Warnings.Columns.Add("기준 주소");
        }

        /// <summary>row의 주소에 Index를 적용할지 판정한다. LIST는 전체 워드를 점유한다.</summary>
        private static bool UsesBit(MapRow row)
        {
            return row.IsPio || (row.Group == null && row.Bit);
        }

        /// <summary>row의 원본 범위와 16진수 Index를 경고용으로 표시한다.</summary>
        private static string Address(MapRow row)
        {
            string address = row.Device + row.Start;
            if (row.Start != row.End)
            {
                address += "~" + row.Device + row.End;
            }
            return UsesBit(row) ? address + ":" + row.Index.ToString("X") : address;
        }

        /// <summary>row를 원본 순서대로 검사한다. 중복이면 최초 기준 행을 기록하고 false를 반환한다.</summary>
        public bool Accept(MapRow row)
        {
            MapRow first;
            string reason = "태그 중복";
            List<MapRow> accepted;
            if (!devices.TryGetValue(row.Device, out accepted))
            {
                accepted = new List<MapRow>();
                devices.Add(row.Device, accepted);
            }

            if (!tags.TryGetValue(row.Tag, out first))
            {
                foreach (MapRow previous in accepted)
                {
                    if (previous.End < row.Start || row.End < previous.Start)
                    {
                        continue;
                    }

                    bool bothBits = UsesBit(previous) && UsesBit(row);
                    if (bothBits && previous.Index != row.Index)
                    {
                        continue;
                    }
                    first = previous;
                    reason = bothBits ? "Bit 중복" : "주소 중복";
                    break;
                }
            }

            if (first != null)
            {
                Warnings.Rows.Add(reason, row.Line, row.Tag, Address(row), first.Line, first.Tag, Address(first));
                return false;
            }
            tags.Add(row.Tag, row);
            accepted.Add(row);
            return true;
        }
    }
}
