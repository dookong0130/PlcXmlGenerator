# PlcXmlGenerator 설계

## 확정된 변환 기준

세부 속성과 XML 예제는 [요구사항](REQUIREMENTS.md)을 따른다. E열이 PIO_로 시작하는 행은 Area와 관계없이 한 그룹에 모은다. 나머지 중 D열에 값이 있고 E열에 _LIST가 포함된 행은 Area별로 처리한다. OPC Tag의 -는 제외 조건이 아니다. 나머지는 일반 Block으로 변환한다.

| 구분 | Item 수 | 검증 기준 |
| --- | --- | --- |
| 일반 | 행당 1 | START 14000 → 014000, NETWORK_STATE → Trigger I |
| PIO | 행당 1 | 최소 주소 다음 워드의 F → 1:15, 비연속 주소도 전체 범위에 포함 |
| Alarm | 16 미만은 Length, 그 외는 16의 배수로 내림 | Length 500이면 496개, 마지막 이름 ALM_000_000496, Offset 30:15 |
| RMS | Length | 600워드의 마지막 이름 PLC_RCP_000_000600, Offset 599 |

## 구현 구조

- 시트 읽기 단계에서 A~N 값(기존 양식 A~M)과 실제 행 번호를 함께 보존한다. 원본 데이터와 중복·제외 내역은 첫 데이터에 6번을 부여한다. 다른 파일 행 번호는 별도로 보존해 검증 오류에 병기한다.
- 검증 단계에서 숫자 변환, 범위, 중복, 지원 타입과 Area를 확인한다. 오류 목록은 행 번호, 태그명, 원인을 담는다.
- 일반, PIO, Alarm, RMS 생성기를 분리한다. 그룹 선언과 참조에 같은 이름을 사용하고 저장 전에 일치 여부를 검사한다.
- XML 전용 API로 들여쓰기와 특수문자 처리를 수행한다. 건수 집계 시 Block 내부의 그룹 참조는 선언 수에 포함하지 않는다.
- 파일 읽기와 대량 변환을 UI 스레드에서 분리한다. 시트 변경 시 이전 결과를 저장하지 않도록 관리한다.

## 적용 기준과 변경 이력

- 최초 구현에서 사용자 답변에 따라 .xls와 .xlsx를 지원한다. 일반 Bit의 Offset은 기존 일반 규칙 0 대신 0:Index를 사용한다. K의 16진수는 십진수로 바꾸며 Points는 일반 규칙대로 Length이다.
- E, G~K, N은 필수이고 L은 Bit 또는 PIO에서 필수이다. A~D, F, M은 선택이다. 빈 행은 건너뛰며 이름은 대소문자를 구분하지 않는다. PIO 영역 혼합과 중복 그룹은 오류이다.
- 미리보기와 저장 파일은 동일한 UTF-8 XML 선언으로 시작한다. XML 루트는 `<PLCDriver version="1.0.0">`로 확정하고 기존 하위 요소 순서를 유지한다. Alarm과 RMS의 공통 000은 XmlGenerator.Code에 둔다.
- 헤더는 E 태그, F SV_PV, H START(기존 양식은 E 태그와 G START)로 탐색한다. 6자리 고정 형식을 위해 START 및 LIST 순번이 999999를 초과하면 오류를 표시한다.
- Workbook은 ExcelDataReader로 모든 시트를 DataTable에 읽는다. Validator는 각 행을 MapRow로 변환한다. BlockBuilder, PioBuilder, AlarmBuilder, RmsBuilder가 요소를 구성하고 XmlGenerator가 XML과 건수를 반환한다.
- MainForm은 파일 처리 중 도구 모음을 잠그고 오류 탭에 실패 내용을 표시한다. 파일 선택을 확정하면 이전 오류를 지우고 첫 시트의 실제 행 수로 하단 상태를 표시한다. 파일 선택을 취소하면 기존 화면을 유지한다. 파일 로그와 별도 사용자 설정은 없다. 전체 통합 문서와 XML을 메모리에 유지하므로 대형 파일은 메모리 사용량이 늘어난다.

## 중복 행 제외

중복으로 정상 데이터까지 저장할 수 없던 문제를 해결하기 위해 Validator가 행을 분류한 뒤 DuplicateFilter로 검사한다. 원본 순서로 채택한 행만 태그 및 영역별 목록에 보관한다. 이름을 먼저 대소문자 구분 없이 비교하고 이름이 다르면 같은 영역의 범위를 비교한다. 여러 행과 겹쳐도 제외 행당 경고 한 건만 기록하며 태그 일치를 우선하고 주소는 첫 충돌을 표시한다.

BlockMap의 PIO_LIST_BLOCK은 기존 PIO_BLOCK_ITEMGROUP을 참조한다. PIO는 실제 입력 행의 비트만 비교하며 그룹 내 빈 워드는 점유하지 않는다. 제외 후 남은 PIO 행으로 범위와 Offset을 다시 계산한다. LIST는 전체 Word 범위를 점유한다. XmlGenerator.Warnings는 중복·제외 내역 표에 연결하고 시트 변경 시 해제한다. 입력 형식 오류, PIO 영역 혼합과 남은 Block 및 ItemGroup 이름 충돌은 저장을 차단한다.

Validator는 필수값 검사 전에 E열에서 Reserve(대소문자 무시)가 포함된 행을 건너뛴다. 원본 DataTable은 유지하며 예약 행은 주소 점유, PIO 범위 계산 및 LIST 전개에 참여하지 않는다.

## Alarm 항목 수 변경

불필요한 XML 항목을 줄이기 위해 기존 Length × 16 전개를 중단했다. AlarmBuilder에서만 항목 수를 조정하므로 Block Points와 주소 중복 검사 범위는 변하지 않는다. 6자리 순번 제한은 RMS와 동일하게 Length 999999까지 허용한다.

## CSV 입력 추가

Workbook에서 확장자가 .csv이면 ExcelDataReader의 CSV 판독기를 사용한다. 쉼표로 구분하며 UTF-8 해석에 실패하면 CP949로 읽는다. 파일명으로 단일 DataTable을 구성하고 헤더 탐색, 열 매핑, 검증, 중복 제외와 XML 생성은 엑셀과 공유한다. 기존 엑셀 판독기와 배포 DLL은 유지한다.

## SV_PV 열 추가

시트별로 헤더를 판별한다. 신규 F열은 원본 표시에만 사용한다. 기존 양식과 비교해 영역부터 한 열씩 이동하며 검증 메시지에도 원본 열 문자를 사용한다. 두 양식의 XML 변환 규칙은 같다.

## 기타 Area의 LIST 지원

고정 Area 제한을 해제하고 AlarmBuilder와 RmsBuilder에 Item 이름 접두어를 전달한다. ALARM은 ALM, RMS는 PLC_RCP를 유지하고 그 외에는 대문자 Area를 사용한다. 신규 Area의 Bit는 AlarmBuilder, Word는 RmsBuilder로 처리한다. Area 이름이 PIO인 LIST와 실제 PIO 태그를 구분하기 위해 PIO 여부는 태그의 PIO_ 접두어로 판정한다.

## 혼합 Area 이름 처리

A(B) 형식은 Validator가 태그의 첫 밑줄 앞부분을 대문자로 변환해 ListPrefix에 저장한다. 그룹명 중복 검사, Block의 그룹 참조와 Item 생성에 같은 접두어를 쓴다. 원본 Area는 유지하므로 혼합 Area의 Bit와 Word 구분은 태그 접두어와 무관하다.

## 헤더 없는 엑셀 복사 범위

MainForm은 교체와 추가 버튼을 구분하고 UI 스레드에서 유니코드 텍스트를 읽는다. Ctrl+V는 교체 버튼으로 연결한다. Workbook.ReadPaste는 .NET Framework의 Microsoft.VisualBasic.FileIO.TextFieldParser로 탭과 인용된 셀을 읽는다. 임시 파일은 만들지 않는다.

현재 표와 별개의 DataTable에서 형식을 검사한 후 성공했을 때만 화면에 반영한다. 교체는 새 표 한 개를 만들고 추가는 현재 시트만 갱신한다. 오류 목록, 중복·제외 내역과 미리보기는 성공 시 초기화한다. 주소와 Type 등 업무 검증은 기존 XML 생성 단계에서 처리한다.

붙여넣기는 각 행의 열 수로 양식을 구분한다. 13열이면 태그 뒤에 빈 SV_PV를 삽입한 후 14열과 같은 헤더 검사와 변환을 수행한다. 14열은 SV_PV 값을 유지한다. 교체와 추가 모두 같은 규칙을 적용한다.

## 드라이버 수집 설정

Validator가 A열을 MapRow.IsPolling에 반영한다. XmlGenerator는 예약 및 중복 제외 후 POLLING 대상 이름을 모아 BlockMap 순서대로 Scan에 한 번씩 등록한다. PIO는 공유 Block 단위로 판단한다. Scan의 Trigger D는 Block 참조에만 적용한다. 기존 화면 집계는 주소표 정의만 세므로 Scan 참조와 LinkTest 항목은 제외한다.

## 원본 표 표시와 삭제

MainForm은 표를 연결할 때 태그와 OPC Tag 열의 전체 값을 측정하고, 나머지 열은 표시 영역을 기준으로 맞춘다. 중복·제외 내역 표는 화면 밖의 긴 태그와 주소도 보이도록 모든 열을 전체 행 기준으로 한 번 측정한다. 긴 셀은 줄바꿈과 표시 행 높이 자동 조절을 적용한다. 정렬에 따른 오삭제를 방지하기 위해 선택한 DataRowView의 실제 DataRow를 확보하고 사용자 확인 후 현재 DataTable에서만 제거한다. 삭제 시 기존 XML과 오류·중복·제외 내역을 무효화한다.

## 파일 대화상자 호환성

사무실에서 첫 파일 선택 시 보고된 DisconnectedContext 경고에 대응해 열기와 저장 모두 AutoUpgradeEnabled를 false로 지정한다. STA UI 스레드에서 경로를 선택하고 대화상자를 해제한 뒤 비동기 읽기 또는 저장을 시작한다. 디버거의 경고 설정은 변경하지 않는다.

## 선택적 중복 주소 재할당

사용자가 옵션을 켜면 DuplicateFilter가 현재 표 전체에서 영역별 숫자 END의 최댓값을 먼저 계산한다. 이때 Reserve, 중복 행 및 그룹 주소도 포함한다. 태그명이 중복되면 제외하고, 후속 일반 행이 주소만 충돌할 때 변환용 MapRow의 Start와 End를 해당 영역의 마지막 END 다음으로 이동한다. 이동 후 태그와 새 범위를 등록한다. Bit는 별도 Word에서 Index를 유지한다. 그룹은 이동하지 않는다. 새 END가 999999를 넘으면 오류로 생성과 저장을 막는다.

## DEC 길이 검사

필수값과 주소 형식을 검증한 뒤 일반 Item의 DEC(Representation I) 길이가 3 이상이면 중복 검사와 재할당 전에 제외한다. 원본은 유지하고 행 번호, 태그, 기존 주소, Points를 중복·제외 내역에 표시한다. 제외된 행은 Scan에 등록하지 않으며 정상 행이 하나도 없으면 저장을 막는다.
