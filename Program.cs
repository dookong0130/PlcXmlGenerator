using System;
using System.Windows.Forms;

namespace PlcXmlGenerator
{
    /// <summary>윈도우 프로그램 진입점.</summary>
    internal static class Program
    {
        /// <summary>화면 테마를 적용하고 메인 폼을 실행한다.</summary>
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}
