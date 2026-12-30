using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace PlcXmlGenerator
{
    /// <summary>공통 Block 및 Item 속성을 구성하고 일반 행을 처리한다.</summary>
    internal static class BlockBuilder
    {
        /// <summary>태그 tag에서 초기 수집 대상 여부를 판정해 Trigger를 반환한다.</summary>
        private static string Trigger(string tag)
        {
            string name = tag.ToUpperInvariant();
            return name.Contains("NETWORK") || name.Contains("EES") || name.Contains("EQUIPMENT") ? "I" : "C";
        }

        /// <summary>name은 이름, offset은 위치, points는 길이, type은 표현, trigger는 수집 조건, list는 배율 적용 여부이다.</summary>
        public static XElement Item(string name, string offset, string points, string type, string trigger, bool list = false)
        {
            return new XElement("Item", new XAttribute("Name", name), new XAttribute("Offset", offset),
                new XAttribute("Points", points), new XAttribute("Representation", type),
                list ? new XAttribute("Multiplier", "1.0") : null,
                new XAttribute("Trigger", trigger), new XAttribute("Value", ""));
        }

        /// <summary>row의 Block에 시작 주소 head와 길이 points를 적용하고 일반 Item 또는 그룹 참조를 넣는다.</summary>
        public static XElement Create(MapRow row, int head, int points)
        {
            return new XElement("Block", new XAttribute("Name", row.Block), new XAttribute("DeviceCode", row.Device),
                new XAttribute("HeadDevice", head.ToString("D6")), new XAttribute("Points", points),
                row.Group == null
                    ? Item(row.Tag, row.Bit ? "0:" + row.Index : "0", points.ToString(), row.Representation, Trigger(row.Tag))
                    : new XElement("ItemGroup", new XAttribute("Name", row.Group)));
        }
    }

    /// <summary>PIO 주소의 빈 워드도 Block 범위에 포함한다.</summary>
    internal static class PioBuilder
    {
        /// <summary>rows의 비트를 group에 넣고 전체 주소 범위의 Block을 반환한다.</summary>
        public static XElement Create(List<MapRow> rows, XElement group)
        {
            int head = rows.Min(row => row.Start);
            foreach (MapRow row in rows)
            {
                group.Add(BlockBuilder.Item(row.Tag, (row.Start - head) + ":" + row.Index, "1:1", "BIT", "C"));
            }
            return BlockBuilder.Create(rows[0], head, checked(rows.Max(row => row.End) - head + 1));
        }
    }

    /// <summary>Alarm 및 Bit LIST 항목을 16비트 단위로 생성한다.</summary>
    internal static class AlarmBuilder
    {
        private const int BitsPerWord = 16;

        /// <summary>length 기준으로 prefix를 이름 앞에 붙인 비트 항목을 group에 추가한다.</summary>
        public static void Add(XElement group, int length, string prefix)
        {
            // 한 워드 미만은 그대로 생성하고 나머지는 완전한 워드 단위로 내린다.
            int count = length < BitsPerWord ? length : length - length % BitsPerWord;
            for (int i = 0; i < count; i++)
            {
                group.Add(BlockBuilder.Item(prefix + "_" + XmlGenerator.Code + "_" + (i + 1).ToString("D6"),
                    i / BitsPerWord + ":" + i % BitsPerWord, "1:1", "BIT", "C", true));
            }
        }
    }

    /// <summary>RMS 및 Word LIST 데이터를 워드별로 전개한다.</summary>
    internal static class RmsBuilder
    {
        /// <summary>prefix를 이름 앞에 붙인 워드 항목을 length개만큼 group에 추가한다.</summary>
        public static void Add(XElement group, int length, string prefix)
        {
            for (int i = 0; i < length; i++)
            {
                group.Add(BlockBuilder.Item(prefix + "_" + XmlGenerator.Code + "_" + (i + 1).ToString("D6"),
                    i.ToString(), "1", "I", "C", true));
            }
        }
    }

    /// <summary>선택 시트의 검증 결과와 저장 가능한 XML을 보관한다.</summary>
    internal sealed class XmlGenerator
    {
        private static readonly Encoding XmlEncoding = new UTF8Encoding(false);
        private const string RootName = "PLCDriver";
        private const string DriverVersion = "1.0.0";
        internal const string Code = "000";
        public List<string> Errors { get; } = new List<string>();
        public DataTable Warnings { get; }
        public string Xml { get; private set; }
        public string Summary { get; private set; }

        /// <summary>table을 검증한 뒤 선언과 참조가 일치하는 경우에만 XML을 완성한다.</summary>
        /// <param name="table">검증할 원본 시트</param>
        /// <param name="reassign">중복 일반 주소의 자동 재할당 여부</param>
        public XmlGenerator(DataTable table, bool reassign = false)
        {
            var duplicates = new DuplicateFilter(reassign);
            Warnings = duplicates.Warnings;
            List<MapRow> rows = Validator.Validate(table, Errors, duplicates);
            if (Errors.Count > 0)
            {
                return;
            }

            var groups = new XElement("ItemGroupCollection");
            var blocks = new XElement("BlockMap");
            var root = new XElement(RootName, new XAttribute("version", DriverVersion), groups, blocks);
            List<MapRow> pio = rows.Where(row => row.IsPio).ToList();
            foreach (MapRow row in rows)
            {
                if (row.IsPio && row != pio[0])
                {
                    continue;
                }

                XElement block;
                if (row.Group == null)
                {
                    block = BlockBuilder.Create(row, row.Start, row.Length);
                }
                else
                {
                    var group = new XElement("ItemGroup", new XAttribute("Name", row.Group));
                    groups.Add(group);
                    if (row.IsPio)
                    {
                        block = PioBuilder.Create(pio, group);
                    }
                    else
                    {
                        // 기존 두 Area는 입력 Type과 무관하게 고유 이름과 생성 방식을 유지한다.
                        if (row.Area == "ALARM" || (row.Area != "RMS" && row.Bit))
                        {
                            AlarmBuilder.Add(group, row.Length, row.Area == "ALARM" ? "ALM" : row.ListPrefix);
                        }
                        else
                        {
                            RmsBuilder.Add(group, row.Length, row.Area == "RMS" ? "PLC_RCP" : row.ListPrefix);
                        }
                        block = BlockBuilder.Create(row, row.Start, row.Length);
                    }

                    if ((string)block.Element("ItemGroup")?.Attribute("Name") != (string)group.Attribute("Name"))
                    {
                        Errors.Add(row.Error("ItemGroup 참조 불일치"));
                        return;
                    }
                }
                blocks.Add(block);
            }
            Summary = string.Format("Block {0:N0}    ItemGroup {1:N0}    Item {2:N0}",
                blocks.Elements().Count(), groups.Elements().Count(), root.Descendants("Item").Count());
            Summary += string.Format("    중복 제외 {0:N0}건    재할당 {1:N0}건    DEC 제외 {2:N0}건",
                Warnings.Rows.Count - duplicates.ReassignedCount - duplicates.DecExcludedCount,
                duplicates.ReassignedCount, duplicates.DecExcludedCount);
            // Scan 참조와 LinkTest의 고정 Item은 주소표의 생성 건수에 포함하지 않는다.
            root.Add(CreateDataGathering(rows, blocks));
            root.Add(new XElement("Transaction", new XElement("Receive"), new XElement("Send")));

            // StringBuilder용 XmlWriter의 기본 UTF-16 선언 대신 실제 저장 인코딩으로 선언을 만든다.
            var declaration = new XDeclaration("1.0", XmlEncoding.WebName, null);
            var buffer = new StringBuilder();
            buffer.AppendLine(declaration.ToString());
            var settings = new XmlWriterSettings { Indent = true, IndentChars = "    ", OmitXmlDeclaration = true };
            using (var writer = XmlWriter.Create(buffer, settings))
            {
                root.WriteTo(writer);
            }
            Xml = buffer.ToString();
        }

        /// <summary>수집 대상과 고정 통신 설정을 담은 DataGathering 요소를 생성한다.</summary>
        /// <param name="rows">예약 및 중복 제외 후 채택된 원본 행</param>
        /// <param name="blocks">등록 순서와 참조 이름의 기준이 되는 BlockMap</param>
        /// <returns>Scan, OnDemand, LinkTest를 순서대로 담은 요소</returns>
        private static XElement CreateDataGathering(List<MapRow> rows, XElement blocks)
        {
            var scan = CreateMultiBlock("SCAN_MULTIBLOCK", 200);
            scan.Add(new XAttribute("NetworkNo", ""), new XAttribute("PCNo", ""));

            // PIO는 여러 행이 한 Block을 공유하므로 POLLING 행이 하나라도 있으면 한 번만 등록한다.
            var targets = new HashSet<string>(rows.Where(row => row.IsPolling).Select(row => row.Block));
            foreach (XElement block in blocks.Elements("Block"))
            {
                string name = (string)block.Attribute("Name");
                if (targets.Contains(name))
                {
                    scan.Add(new XElement("Block", new XAttribute("Name", name), new XAttribute("Trigger", "D")));
                }
            }

            // 주소표에 NETWORK_STATE가 없어도 드라이버의 고정 LinkTest 설정은 유지한다.
            var link = CreateMultiBlock("MULTIBLOCK", 12000);
            link.Add(new XElement("Block", new XAttribute("Name", "NETWORK_STATE_BLOCK"),
                new XElement("Item", new XAttribute("Name", "NETWORK_STATE"), new XAttribute("Value", "1"))));

            return new XElement("DataGathering", new XElement("Scan", scan),
                new XElement("OnDemand"), new XElement("LinkTest", link));
        }

        /// <summary>Scan과 LinkTest가 공유하는 MultiBlock 기본 속성을 구성한다.</summary>
        /// <param name="name">MultiBlock 이름</param>
        /// <param name="interval">드라이버에 전달할 Interval 값</param>
        private static XElement CreateMultiBlock(string name, int interval)
        {
            return new XElement("MultiBlock", new XAttribute("Name", name), new XAttribute("Interval", interval),
                new XAttribute("StartUp", "true"), new XAttribute("Priority", "5"), new XAttribute("LogMode", "NORMAL"));
        }

        /// <summary>검증된 미리보기 전체를 path에 UTF-8로 저장한다.</summary>
        public void Save(string path)
        {
            if (Xml == null)
            {
                throw new InvalidOperationException("먼저 오류를 수정하세요.");
            }
            File.WriteAllText(path, Xml, XmlEncoding);
        }
    }
}
