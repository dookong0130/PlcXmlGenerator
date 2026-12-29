# PlcXmlGenerator

Excel 또는 CSV 형식의 PLC 주소표를 읽어 설비 설정용 XML을 만든다. 실제 PLC 연결이나 쓰기 동작은 없다.

## 빌드와 배포

Windows에서 Visual Studio 2022의 .NET 데스크톱 개발 도구와 .NET Framework 4.6.2 대상 팩을 설치하고 PlcXmlGenerator.sln을 연다. Debug 또는 Release, Any CPU로 솔루션을 빌드한다. 개발자 명령 프롬프트에서는 `MSBuild PlcXmlGenerator.sln /p:Configuration=Release`를 실행한다.

대상 PC에는 .NET Framework 4.6.2 이상이 필요하다. bin 아래 해당 구성 폴더 전체를 복사하고 PlcXmlGenerator.exe를 실행한다. Excel 설치, 인터넷, 별도 설정이 필요 없다. [ExcelDataReader 3.7.0](https://www.nuget.org/packages/ExcelDataReader/3.7.0)의 net462 DLL을 사용한다. 배포 시 lib/LICENSE.txt(MIT)를 동봉한다.

## 사용 순서

1. **파일 열기**에서 .xls, .xlsx 또는 .csv 파일을 선택한다. 엑셀은 시트를 고르고 CSV는 파일명으로 표시된 단일 시트를 사용한다.
2. 같은 행에 E열 ‘태그’와 F열 ‘SV_PV’, H열 ‘START’가 있는 첫 헤더를 찾는다. 그 아래의 비어 있지 않은 모든 행을 읽으므로 하단 설명 행은 별도 시트로 옮긴다. 수식은 Excel에서 계산한 뒤 저장해 둔다.
3. **원본 데이터**에서 원본 행 번호와 A~N열을 확인한다. E, G~K 및 N은 필수이며 Bit와 PIO에는 L열에 0~F 한 자리를 입력한다. 상세 양식은 [요구사항](REQUIREMENTS.md)을 참조한다.
4. **XML 생성**을 누른다. 오류가 있으면 오류 목록에서 행 번호와 태그를 확인한 뒤 원본을 수정하고 다시 연다.
5. **XML 미리보기**에서 내용과 하단의 생성 수를 확인하고 **XML 저장**으로 UTF-8 파일을 저장한다. 시트를 변경하면 다시 생성해야 한다.

XML 루트는 `<PLCDriver version="1.0.0">`이다. 일반 Bit의 Offset은 0:Index이며 Index는 십진수로 변환한다. 실제 적용 전 [설계 기준](DESIGN.md)을 확인한다.

E열 태그에 `RESERVED`(대소문자 무시) 또는 `리저브드`가 포함되면 원본 데이터 화면에만 표시한다. 예약 행은 XML과 중복 내역에 포함되지 않는다. 예약 행만 있는 시트는 빈 XML을 저장하지 않도록 안내한다.

## 중복 내역 확인

XML 생성 후 **중복 내역** 탭에서 제외 사유와 양쪽의 원본 행 번호, 태그, 주소를 확인한다. 하단에는 제외된 행 수가 표시된다. 경고만 있으면 나머지 데이터를 저장할 수 있다. 필수값이나 형식 오류가 있으면 오류 목록을 확인한다.

- 화면 정렬과 관계없이 원본에서 먼저 채택된 행을 유지한다. 예를 들어 NETWORK_STATE가 D14000, D15000 순서로 나오면 D14000만 생성한다.
- 같은 영역의 Word는 START~END 중 한 주소만 겹쳐도 뒤 행 전체를 제외한다. Word와 Bit 사이에도 이 규칙을 적용한다. 모든 LIST는 전체 워드 범위를 사용한다.
- Bit와 PIO는 같은 주소라도 Index가 다르면 허용한다. 경고에서는 D100:A처럼 원본 16진수 기준으로 표시한다.

## Alarm 생성 개수

Length가 1~15이면 그대로 생성하고 16 이상이면 16의 배수로 내린다. 예를 들어 Length가 500이면 Item은 496개이고 마지막 Offset은 `30:15`이다. Block Points는 500이며 주소 중복 검사는 전체 범위에 적용한다.

## 엑셀에서 직접 붙여넣기

엑셀에서 헤더를 제외한다. SV_PV가 없으면 A~M(13열), 있으면 A~N(14열)을 선택해 Ctrl+C로 복사한다. 값이 없는 열도 선택 범위에 포함한다. 클립보드에 표를 텍스트로 복사할 수 있는 환경에서 사용한다.

- **붙여넣기** 또는 **Ctrl+V**는 열어 둔 시트 목록 전체를 새 표 하나로 교체한다.
- **추가 붙여넣기**는 선택한 시트의 마지막 행 뒤에 추가한다. 현재 표가 없으면 새 표를 만든다. 여러 시트에서 필요한 범위만 모을 때는 첫 범위에만 붙여넣기를 사용한다.
- 붙여넣은 첫 데이터는 1행부터 표시한다. 추가한 데이터는 기존 마지막 행 번호 다음부터 이어진다. 빈 행은 건너뛴다. 두 양식을 섞어 붙여넣을 수 있다. 13열 데이터에는 빈 SV_PV를 자동으로 넣어 화면에 14열로 표시한다.
- **XML 생성**을 눌러 합쳐진 표 전체의 입력값과 중복을 검사한다. 붙여넣기는 원본 파일을 변경하지 않는다.

## CSV 입력

회사 정책상 내보내기가 허용된 주소표는 필요한 시트만 **CSV UTF-8(쉼표로 분리)** 형식으로 저장한다. 한글 Windows의 일반 CSV(CP949)도 지원한다. 파일 확장자만 바꾸면 변환되지 않는다.

아래 헤더와 열 순서를 유지한다. F열 SV_PV 값은 표시용으로 비워도 된다. 기존 13열 양식(E열 태그, G열 START)도 지원한다.

```csv
데이터 수집유형,대상설비종류,방향,Area,태그,SV_PV,영역,START,END,Length,Type,Index,OPC Tag,Type
```

빈 열은 구분자를 유지한다. 값에 쉼표가 있으면 큰따옴표로 감싸고 값 안의 큰따옴표는 두 번 쓴다. CSV 행 번호는 헤더와 빈 행을 포함한 레코드 순서이며 따옴표 안의 줄바꿈은 같은 행으로 처리한다.

## 기타 Area의 LIST

D열 Area가 있고 태그에 `_LIST`가 포함되면 그룹으로 만든다. PIO_로 시작하는 태그는 PIO 규칙이 우선이다. Area가 비어 있으면 일반 태그로 처리한다.

Alarm과 RMS는 기존 규칙을 유지한다. 다른 Area는 K열(기존 J열) Type이 Bit이면 Alarm처럼, Word이면 RMS처럼 생성한다. 예를 들어 Area가 Temp라면 그룹명은 TEMP_BLOCK_ITEMGROUP이고 첫 Item은 TEMP_000_000001이다. Bit의 Index는 기존처럼 0~F로 입력하며 LIST Offset은 0:0부터 자동으로 계산한다. 같은 그룹명은 하나만 허용한다.

Area가 `FDC(SVID)`처럼 괄호를 포함하면 태그의 첫 밑줄 앞부분을 대문자로 사용한다. 예를 들어 `SVID_INFO_LIST`의 그룹명은 `SVID_BLOCK_ITEMGROUP`, 첫 Item은 `SVID_000_000001`이다. Block 이름은 기존처럼 `SVID_INFO_LIST_BLOCK`이다.

## 주기 수집과 LinkTest

A열 데이터 수집유형이 `POLLING`인 행의 Block만 Scan에 등록한다. 대소문자는 구분하지 않는다. 빈 값이나 다른 유형도 BlockMap에는 유지한다. PIO는 채택된 행 중 하나라도 POLLING이면 PIO_LIST_BLOCK을 한 번 등록한다.

LinkTest에는 항상 NETWORK_START_BLOCK과 NETWORK_START(Value 1)가 들어간다. 주소표에 해당 태그가 없어도 BlockMap에 새 주소를 만들지는 않는다. 실제 적용 전 드라이버의 참조 대상을 확인한다.
