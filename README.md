# PlcXmlGenerator

Excel PLC 주소표를 읽어 설비 설정용 XML을 만든다. 실제 PLC 연결이나 쓰기 동작은 없다.

## 빌드와 배포

Windows에서 Visual Studio 2022의 .NET 데스크톱 개발 도구와 .NET Framework 4.6.2 대상 팩을 설치하고 PlcXmlGenerator.sln을 연다. Debug 또는 Release, Any CPU로 솔루션을 빌드한다. 개발자 명령 프롬프트에서는 `MSBuild PlcXmlGenerator.sln /p:Configuration=Release`를 실행한다.

대상 PC에는 .NET Framework 4.6.2 이상이 필요하다. bin 아래 해당 구성 폴더 전체를 복사하고 PlcXmlGenerator.exe를 실행한다. Excel 설치, 인터넷, 별도 설정이 필요 없다. [ExcelDataReader 3.7.0](https://www.nuget.org/packages/ExcelDataReader/3.7.0)의 net462 DLL을 사용한다. 배포 시 lib/LICENSE.txt(MIT)를 동봉한다.

## 사용 순서

1. **엑셀 열기**에서 저장된 .xls 또는 .xlsx 파일을 선택한다. 시트 목록에서 주소표를 고른다.
2. 같은 행에 E열 ‘태그’와 G열 ‘START’가 있는 첫 헤더를 찾는다. 그 아래의 비어 있지 않은 모든 행을 읽으므로 하단 설명 행은 별도 시트로 옮긴다. 수식은 Excel에서 계산한 뒤 저장해 둔다.
3. **엑셀 데이터**에서 원본 행 번호와 A~M열을 확인한다. E~J 및 M은 필수이며 Bit와 PIO에는 K열에 0~F 한 자리를 입력한다. 상세 양식은 [요구사항](REQUIREMENTS.md)을 참조한다.
4. **XML 생성**을 누른다. 오류가 있으면 오류 목록에서 행 번호와 태그를 확인한 뒤 원본을 수정하고 다시 연다.
5. **XML 미리보기**에서 내용과 하단의 생성 수를 확인하고 **XML 저장**으로 UTF-8 파일을 저장한다. 시트를 변경하면 다시 생성해야 한다.

루트는 임시로 PlcConfig를 사용한다. 일반 Bit의 Offset은 0:Index이며 Index는 십진수로 변환한다. 실제 적용 전 대상 시스템의 루트명과 [설계 기준](DESIGN.md)을 확인한다.
