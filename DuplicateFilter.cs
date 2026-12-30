using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;

namespace PlcXmlGenerator
{
    /// <summary>XML에 채택한 원본 행만 태그와 영역별 주소 범위에 등록한다.</summary>
    internal sealed class DuplicateFilter
    {
        private readonly Dictionary<string, MapRow> tags =
            new Dictionary<string, MapRow>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, List<MapRow>> devices =
            new Dictionary<string, List<MapRow>>(StringComparer.OrdinalIgnoreCase);

        private readonly Dictionary<string, int> lastEnds =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly bool reassign;

        public int DecExcludedCount { get; private set; }
        public int ReassignedCount { get; private set; }
        public DataTable Warnings { get; } = new DataTable();

        /// <summary>중복 내역 표와 주소 재할당 설정을 준비한다.</summary>
        /// <param name="reassign">일반 태그의 주소 충돌을 새 주소로 처리할지 여부</param>
        public DuplicateFilter(bool reassign)
        {
            this.reassign = reassign;
            Warnings.Columns.Add("처리 사유");
            Warnings.Columns.Add("대상 행", typeof(int));
            Warnings.Columns.Add("대상 태그");
            Warnings.Columns.Add("기존 주소");
            Warnings.Columns.Add("기준 행", typeof(int));
            Warnings.Columns.Add("기준 태그");
            Warnings.Columns.Add("기준 주소");
            Warnings.Columns.Add("처리 결과");
            Warnings.Columns.Add("변경 주소");
        }

        /// <summary>뒤쪽 원본 주소와 겹치지 않도록 영역별 최대 END를 먼저 구한다.</summary>
        /// <param name="table">현재 시트 전체</param>
        /// <param name="shift">SV_PV 열 유무에 따른 열 이동량</param>
        public void PrepareAddresses(DataTable table, int shift)
        {
            if(!reassign)
            {

                return;
            }

            foreach(DataRow data in table.Rows)
            {
                string device = (string)data[6 + shift];
                int end;
                int previous;

                // 예약 행을 포함한 원본 범위 뒤에 배치한다. 형식 검사는 Validator에서 처리한다.
                if(int.TryParse((string)data[8 + shift], NumberStyles.None, CultureInfo.InvariantCulture, out end) &&
                    (!lastEnds.TryGetValue(device, out previous) || previous < end))
                {
                    lastEnds[device] = end;
                }
            }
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

            if(row.Start != row.End)
            {
                address += "~" + row.Device + row.End;
            }

            return UsesBit(row) ? address + ":" + row.Index.ToString("X") : address;
        }

        /// <summary>원본 순서로 DEC 길이와 중복을 검사하고 XML에 포함할 행인지 반환한다.</summary>
        /// <param name="row">원본과 별개로 생성한 변환용 행</param>
        /// <param name="errors">재할당 범위 초과를 기록할 오류 목록</param>
        public bool Accept(MapRow row, List<string> errors)
        {
            // LIST와 PIO의 개별 Item은 1 또는 1:1이다. 일반 DEC만 주소 등록과 재할당 전에 제외한다.
            if(row.Group == null && row.Representation == "I" && row.Length >= 3)
            {
                DecExcludedCount++;
                Warnings.Rows.Add("DEC Points=" + row.Length + " (최대 2)", row.Line, row.Tag, Address(row),
                    DBNull.Value, "-", "-", "제외", "-");

                return false;
            }

            MapRow first;
            string reason = "태그 중복";
            List<MapRow> accepted;

            if(!devices.TryGetValue(row.Device, out accepted))
            {
                accepted = new List<MapRow>();
                devices.Add(row.Device, accepted);
            }

            bool duplicateTag = tags.TryGetValue(row.Tag, out first);

            if(!duplicateTag)
            {
                foreach(MapRow previous in accepted)
                {
                    if(previous.End < row.Start || row.End < previous.Start)
                    {
                        continue;
                    }

                    bool bothBits = UsesBit(previous) && UsesBit(row);

                    if(bothBits && previous.Index != row.Index)
                    {
                        continue;
                    }

                    first = previous;
                    reason = bothBits ? "Bit 중복" : "주소 중복";
                    break;
                }
            }

            if(first != null)
            {
                string original = Address(row);

                if(!reassign || duplicateTag || row.Group != null)
                {
                    Warnings.Rows.Add(reason, row.Line, row.Tag, original, first.Line, first.Tag, Address(first), "제외", "-");

                    return false;
                }

                int last = lastEnds[row.Device];

                if((long)last + row.Length > 999999)
                {
                    errors.Add(row.Error("재할당 주소가 " + row.Device + "999999를 초과합니다."));

                    return false;
                }

                // Bit도 별도 워드로 옮기며 원래 Index와 Length는 변경하지 않는다.
                row.Start = last + 1;
                row.End = last + row.Length;
                lastEnds[row.Device] = row.End;
                ReassignedCount++;
                Warnings.Rows.Add(reason, row.Line, row.Tag, original, first.Line, first.Tag, Address(first), "재할당", Address(row));
            }

            tags.Add(row.Tag, row);
            accepted.Add(row);

            return true;
        }
    }
}
