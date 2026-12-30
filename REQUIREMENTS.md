# PLC Excel to XML 변환 프로그램 개발 요청

## 1. 프로젝트 생성

엑셀에 작성된 PLC Address Map을 읽어서 지정된 형식의 XML 파일을 자동 생성하는 프로그램을 만들어줘.

전역 AGENTS.md 개발 규칙을 준수하고 아래 환경으로 신규 프로젝트를 생성해줘.

- 프로젝트명: PlcXmlGenerator
- 생성 경로: `D:\Git\PlcXmlGenerator`
- C# Windows Forms
- Visual Studio 2022
- .NET Framework 4.6.2
- Any CPU
- Designer 기반 화면 구성
- 폐쇄망 환경에서 실행 가능
- Microsoft Excel 설치 없이 엑셀 파일 읽기 가능
- 외부 라이브러리는 라이선스 및 Framework 호환성을 확인하여 선정
- GitHub 업로드는 별도 요청 전까지 진행하지 않음

## 2. 프로그램 주요 기능

- 엑셀 파일 불러오기
- 엑셀 시트 선택
- 엑셀 데이터 DataGridView 표시
- XML 생성
- 생성된 XML 미리보기
- XML 파일 저장
- 데이터 유효성 검사
- 변환 오류 발생 시 해당 엑셀 행과 오류 내용 표시
- 생성된 Block, ItemGroup, Item 개수 표시

## 3. 엑셀 양식

| 열 | 컬럼명 | 예시 |
|---|---|---|
| A | 데이터 수집유형 | POLLING |
| B | 대상설비종류 | |
| C | 방향 | |
| D | Area | Alarm, RMS |
| E | 태그 | NETWORK_STATE |
| F | SV_PV | |
| G | 영역 | D |
| H | START | 14000 |
| I | END | 14000 |
| J | Length | 1 |
| K | Type | Word, Bit |
| L | Index | -, 0~F |
| M | OPC Tag | NETWORK_STATE |
| N | Type | DEC, BOOL, ASCII |

F열 SV_PV는 표시용이며 값은 선택이다. K열과 N열은 컬럼명이 동일하므로 열 위치를 기준으로 구분한다.

## 4. 일반 Block 생성 규칙

| XML 속성 | 생성 규칙 |
|---|---|
| Name | 태그명 + `_BLOCK` |
| DeviceCode | G열 영역 |
| HeadDevice | H열 START를 앞에 0을 채워 6자리로 변환 |
| Points | J열 Length |

## 5. 일반 Item 생성 규칙

| XML 속성 | 생성 규칙 |
|---|---|
| Name | E열 태그 |
| Offset | 0 |
| Points | J열 Length |
| Representation | N열 Type 변환 |
| Trigger | 태그명 기준 결정 |
| Value | 빈 문자열 |

### Representation 변환

| Type | Representation |
|---|---|
| DEC | I |
| ASCII | A |
| BOOL | BIT |

### Trigger 변환

태그명에 아래 문자열이 포함되어 있으면 대소문자 구분 없이 `I`를 적용한다.

- NETWORK
- EES
- EQUIPMENT

나머지는 모두 `C`를 적용한다.

향후 Trigger 규칙이 변경될 수 있으므로 별도 메서드로 분리한다.

### XML 생성 예시

```xml
<BlockMap>
    <Block Name="NETWORK_STATE_BLOCK" DeviceCode="D" HeadDevice="014000" Points="1">
        <Item Name="NETWORK_STATE" Offset="0" Points="1" Representation="I" Trigger="I" Value=""/>
    </Block>

    <Block Name="EES_MODE_BLOCK" DeviceCode="D" HeadDevice="014001" Points="1">
        <Item Name="EES_MODE" Offset="0" Points="1" Representation="I" Trigger="I" Value=""/>
    </Block>

    <Block Name="CURRENT_CARRIER_ID_01_BLOCK" DeviceCode="D" HeadDevice="018269" Points="10">
        <Item Name="CURRENT_CARRIER_ID_01" Offset="0" Points="10" Representation="A" Trigger="C" Value=""/>
    </Block>
</BlockMap>
```

## 6. PIO 데이터 생성 규칙

태그명이 `PIO_`로 시작하면 IN, OUT 및 번호에 관계없이 모두 하나의 ItemGroup으로 생성한다.

Area가 비어 있어도 적용한다.

| 항목 | 생성 규칙 |
|---|---|
| Block Name | PIO_LIST_BLOCK |
| ItemGroup Name | PIO_BLOCK_ITEMGROUP |
| HeadDevice | 그룹 내 최소 START 주소를 6자리로 변환 |
| Block Points | 최대 END - 최소 START + 1 |
| Item Name | 엑셀 태그명 |
| Offset | (현재 START - 최소 START):Index |
| Points | 1:1 |
| Representation | BIT |
| Trigger | C |
| Value | 빈 문자열 |

Index는 엑셀의 16진수 값을 10진수로 변환한다.

- A → 10
- B → 11
- C → 12
- D → 13
- E → 14
- F → 15

### XML 생성 예시

```xml
<ItemGroupCollection>
    <ItemGroup Name="PIO_BLOCK_ITEMGROUP">
        <Item Name="PIO_IN_1_1SIGNAL" Offset="0:0" Points="1:1" Representation="BIT" Trigger="C" Value=""/>
        <Item Name="PIO_IN_1_2SIGNAL" Offset="0:1" Points="1:1" Representation="BIT" Trigger="C" Value=""/>
        <Item Name="PIO_OUT_1_3SIGNAL" Offset="0:10" Points="1:1" Representation="BIT" Trigger="C" Value=""/>
        <Item Name="PIO_OUT_1_8SIGNAL" Offset="0:15" Points="1:1" Representation="BIT" Trigger="C" Value=""/>
        <Item Name="PIO_IN_2_1SIGNAL" Offset="1:0" Points="1:1" Representation="BIT" Trigger="C" Value=""/>
    </ItemGroup>
</ItemGroupCollection>

<BlockMap>
    <Block Name="PIO_LIST_BLOCK" DeviceCode="D" HeadDevice="018209" Points="2">
        <ItemGroup Name="PIO_BLOCK_ITEMGROUP"/>
    </Block>
</BlockMap>
```

## 7. LIST 데이터 생성 규칙

아래 두 조건을 모두 만족하면 ItemGroup 형태로 생성한다.

- D열 Area에 값이 존재
- E열 태그명에 `_LIST` 포함

Block의 DeviceCode, HeadDevice, Points는 일반 Block과 동일하게 엑셀 데이터를 기준으로 생성한다.

OPC Tag가 `-`여도 생성 대상에 포함한다.

### 7-1. Alarm

| 항목 | 생성 규칙 |
|---|---|
| Area | Alarm |
| ItemGroup Name | ALARM_BLOCK_ITEMGROUP |
| Item Name | ALM_000_ + 6자리 순번 |
| 생성 개수 | Length가 16 미만이면 그대로, 16 이상이면 16의 배수로 내림 |
| Offset | (순번-1) / 16의 정수 몫 : (순번-1) % 16 |
| Points | 1:1 |
| Representation | BIT |
| Multiplier | 1.0 |
| Trigger | C |
| Value | 빈 문자열 |

순번은 1부터 시작한다.

Length가 10이면 10개, 500이면 496개의 Item을 생성한다. Block Points는 Length를 유지한다.

```xml
<ItemGroup Name="ALARM_BLOCK_ITEMGROUP">
    <Item Name="ALM_000_000001" Offset="0:0" Points="1:1" Representation="BIT" Multiplier="1.0" Trigger="C" Value=""/>
    <Item Name="ALM_000_000002" Offset="0:1" Points="1:1" Representation="BIT" Multiplier="1.0" Trigger="C" Value=""/>
    <Item Name="ALM_000_000016" Offset="0:15" Points="1:1" Representation="BIT" Multiplier="1.0" Trigger="C" Value=""/>
    <Item Name="ALM_000_000017" Offset="1:0" Points="1:1" Representation="BIT" Multiplier="1.0" Trigger="C" Value=""/>
    <Item Name="ALM_000_000496" Offset="30:15" Points="1:1" Representation="BIT" Multiplier="1.0" Trigger="C" Value=""/>
</ItemGroup>
```

```xml
<Block Name="ALARM_INFO_LIST_BLOCK" DeviceCode="D" HeadDevice="015209" Points="500">
    <ItemGroup Name="ALARM_BLOCK_ITEMGROUP"/>
</Block>
```

### 7-2. RMS

| 항목 | 생성 규칙 |
|---|---|
| Area | RMS |
| ItemGroup Name | RMS_BLOCK_ITEMGROUP |
| Item Name | PLC_RCP_000_ + 6자리 순번 |
| 생성 개수 | Length |
| Offset | 순번 - 1 |
| Points | 1 |
| Representation | I |
| Multiplier | 1.0 |
| Trigger | C |
| Value | 빈 문자열 |

순번은 1부터 시작한다.

Length가 600이면 600개의 Item을 생성한다.

```xml
<ItemGroup Name="RMS_BLOCK_ITEMGROUP">
    <Item Name="PLC_RCP_000_000001" Offset="0" Points="1" Representation="I" Multiplier="1.0" Trigger="C" Value=""/>
    <Item Name="PLC_RCP_000_000002" Offset="1" Points="1" Representation="I" Multiplier="1.0" Trigger="C" Value=""/>
    <Item Name="PLC_RCP_000_000600" Offset="599" Points="1" Representation="I" Multiplier="1.0" Trigger="C" Value=""/>
</ItemGroup>
```

```xml
<Block Name="RCP_INFO_LIST_BLOCK" DeviceCode="D" HeadDevice="014609" Points="600">
    <ItemGroup Name="RMS_BLOCK_ITEMGROUP"/>
</Block>
```

Alarm과 RMS의 Item 이름 중간에 있는 `000`은 현재 고정값으로 사용하고 향후 변경할 수 있도록 별도 상수로 관리한다.

### 7-3. 기타 Area

기존 Alarm, RMS와 PIO의 처리 우선순위는 유지한다. 나머지 LIST는 대문자 Area를 사용해 그룹명을 `{AREA}_BLOCK_ITEMGROUP`, Item 이름을 `{AREA}_000_000001`부터 생성한다. Bit는 7-1, Word는 7-2의 개수, Offset, Points, Representation, Multiplier, Trigger, Value를 적용한다. Area가 비어 있으면 일반 Block으로 처리한다.

Area가 A(B) 형식이면 대문자 Area 대신 태그의 첫 밑줄 앞부분을 대문자로 사용한다. FDC(SVID)와 SVID_INFO_LIST의 조합은 SVID를 사용한다. 첫 밑줄 앞이 비어 있으면 해당 행에 오류를 표시한다.

## 8. XML 공통 규칙

- 모든 Point 속성은 `Points`로 통일한다.
- ItemGroup 선언명과 Block 참조명은 반드시 일치해야 한다.
- ItemGroupCollection 내부에 모든 ItemGroup을 생성한다.
- BlockMap 내부에 모든 Block을 생성한다.
- XML 특수문자를 정상 처리한다.
- UTF-8로 저장하고 첫 줄에 `<?xml version="1.0" encoding="utf-8"?>`를 출력한다.
- XML 들여쓰기를 적용한다.
- 문자열 직접 조립을 지양하고 XML 전용 클래스를 사용한다.
- 최상위 루트는 `<PLCDriver version="1.0.0">`로 생성한다.
- 정의되지 않은 변환 규칙은 임의로 결정하지 않고 사용자에게 확인한다.

## 9. 유효성 검사

- 필수 데이터 누락
- START, END, Length 숫자 형식 오류
- END - START + 1과 Length 불일치
- Bit Index 범위 오류
- 중복 태그명
- 중복 Block 및 ItemGroup 이름
- 지원하지 않는 Type
- LIST Area의 XML 문자 유효성
- ItemGroup 참조 오류

오류가 발생하면 엑셀 행 번호, 태그명, 오류 원인을 표시한다.

## 10. 프로그램 설계

다음 기능별로 클래스를 분리하여 관리한다.

- 엑셀 파일 읽기
- 엑셀 데이터 모델
- 데이터 유효성 검사
- 일반 Block 생성
- PIO 그룹 생성
- Alarm 그룹 생성
- RMS 그룹 생성
- XML 생성 및 저장
- 화면 및 이벤트 처리

향후 Area 종류 및 변환 규칙을 추가하기 쉽도록 설계한다.

대량의 Item 생성 시 UI가 멈추지 않도록 처리한다.

## 11. 개발 완료 조건

- Visual Studio에서 솔루션 정상 로딩
- WinForms Designer 정상 로딩
- 전체 솔루션 빌드 성공
- 샘플 엑셀 데이터를 이용한 XML 생성 테스트
- Alarm Length 10과 500에서 각각 10개와 496개 생성 검증
- RMS 600개 생성 검증
- PIO Offset 및 Index 변환 검증
- XML 문법 및 구조 검증
- README.md 작성
- DESIGN.md 작성
- 프로젝트별 AGENTS.md 작성
- 전역 개발 규칙에 따른 Git 초기화

## 12. 최초 요청 이후 확정 사항 (앞 절보다 우선)

.xls 및 .xlsx를 지원한다. 일반 Bit는 Offset="0:Index"로 변환하며 Index는 16진수에서 10진수로 변환한다. E, G~K와 N은 필수, L은 Bit 또는 PIO에서 필수이다. A~D, F와 M은 선택이다. PIO의 G열 영역 혼합 및 그룹 중복은 오류로 처리한다. 이름 비교는 대소문자를 무시하고 빈 행은 건너뛴다.

## 13. 중복 처리 변경 (기존 중복 태그 오류 처리보다 우선)

원본 순서에서 이미 채택한 태그 또는 같은 DeviceCode의 주소 범위와 겹치는 후속 행은 전체를 제외하고 경고한다. Word와 Bit가 겹쳐도 선행 행을 유지한다. 모든 LIST는 Word와 동일하게 검사한다. Bit끼리는 Index가 다르면 같은 주소를 허용한다. 중복·제외 내역에 제외 행과 기준 행의 행 번호, 태그, 주소 및 사유를 표시하고 경고만 있으면 XML 생성과 저장을 허용한다.

## 14. Reserve 태그 제외

E열 태그명에 Reserve(대소문자 무시)가 포함된 행은 원본 화면에 유지하고 XML 변환 대상에서 제외한다.

## 15. CSV 지원

기존 엑셀 입력에 쉼표 구분 CSV를 추가한다. 동일한 A~N열 양식에 기존 변환 및 검증 규칙을 적용한다.

엑셀과 CSV 모두 기존 13열 양식도 지원한다. 이 경우 F열 SV_PV가 없으며 영역부터 마지막 Type까지 한 열씩 앞에 위치한다.

## 16. 엑셀 붙여넣기

헤더 없는 A~M 13열(SV_PV 없음)과 A~N 14열(SV_PV 포함)을 모두 지원한다. 두 양식을 이어 붙이면 13열 데이터의 SV_PV는 빈 값으로 채운다. 붙여넣기 또는 Ctrl+V로 데이터를 교체하고 추가 붙여넣기로 현재 시트의 끝에 이어 붙인다. 복사한 데이터는 6행부터 번호를 매기며 추가 시 기존 번호에 이어서 표시한다. 파일 입력과 같은 XML 생성 및 중복 검사 규칙을 적용한다.

## 17. DataGathering과 Transaction

BlockMap 다음에 DataGathering, Transaction을 순서대로 생성한다. 두 MultiBlock의 공통 속성은 StartUp="true", Priority="5", LogMode="NORMAL"이다.

- Scan은 SCAN_MULTIBLOCK(Interval 200, NetworkNo와 PCNo는 빈 문자열)을 항상 생성한다. 채택한 행 중 A열 POLLING에 해당하는 Block만 Trigger="D"로 참조한다.
- OnDemand는 빈 요소로 유지한다.
- LinkTest는 항상 MULTIBLOCK(Interval 12000)에 NETWORK_STATE_BLOCK과 Item NETWORK_STATE(Value="1")를 생성한다.
- Transaction은 빈 Receive와 Send를 순서대로 포함한다.

## 18. 원본 데이터 화면

파일과 붙여넣기 모두 첫 데이터 행 번호는 6이다. 긴 태그명과 OPC Tag를 확인할 수 있도록 열 너비와 행 높이를 조절한다. 현재 시트에서 선택한 한 행 또는 여러 행을 확인 후 삭제할 수 있어야 한다. 원본 파일과 다른 시트는 유지하고 남은 데이터로 XML을 다시 생성한다.

## 19. 중복 주소 자동 재할당

13절의 기본 제외 규칙을 유지하고 선택적으로 일반 Word와 Bit의 중복 주소만 영역별 최대 END 다음부터 새로 할당한다. Length와 Index를 유지한다. 태그 중복 및 PIO, Alarm, RMS, 기타 LIST는 재할당 대상에서 제외한다. 원본은 유지하며 중복·제외 내역에서 처리 결과와 변경 주소를 확인할 수 있어야 한다.

## 20. DEC 생성 제외

개별 Item의 Points가 3 이상이고 데이터 Type이 DEC이면 XML 생성에서 제외하고 행별 사유와 총 건수를 표시한다. 그룹 전체의 Block Points에는 이 조건을 적용하지 않는다.
