using System;
using System.Globalization;
using System.IO;
using System.Security;
#if !TEST
using System.Security.Principal;
using System.Windows;
#endif

namespace OneMoreTurn
{
    // Only --enable and --disable access Task Scheduler. Normal runs never re-register.
    public static class Schedule
    {
        public static string TaskXml(string sid, string exe, DateTime today)
        {
            string start = today.Date.AddHours(Night.Start).ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);
            string directory = Path.GetDirectoryName(exe);
            return String.Format(CultureInfo.InvariantCulture, @"<Task version=""1.3"" xmlns=""http://schemas.microsoft.com/windows/2004/02/mit/task"">
  <RegistrationInfo>
    <Author>One More Turn</Author>
    <Description>每日 23:00 至次日 06:00 的本地游戏提醒。登录后补启动，白天直接退出。</Description>
  </RegistrationInfo>
  <Triggers>
    <CalendarTrigger>
      <StartBoundary>{0}</StartBoundary>
      <ScheduleByDay><DaysInterval>1</DaysInterval></ScheduleByDay>
    </CalendarTrigger>
    <LogonTrigger><UserId>{1}</UserId></LogonTrigger>
  </Triggers>
  <Principals>
    <Principal id=""Player"">
      <UserId>{1}</UserId>
      <LogonType>InteractiveToken</LogonType>
      <RunLevel>LeastPrivilege</RunLevel>
    </Principal>
  </Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <StartWhenAvailable>true</StartWhenAvailable>
    <AllowStartOnDemand>true</AllowStartOnDemand>
    <Enabled>true</Enabled>
    <Hidden>false</Hidden>
    <WakeToRun>false</WakeToRun>
    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
  </Settings>
  <Actions Context=""Player""><Exec>
    <Command>{2}</Command><WorkingDirectory>{3}</WorkingDirectory>
  </Exec></Actions>
</Task>", start, SecurityElement.Escape(sid), SecurityElement.Escape(exe), SecurityElement.Escape(directory));
        }

#if !TEST
        public static int Configure(bool enable)
        {
            const string title = "One More Turn";
            try
            {
                string sid;
                using (WindowsIdentity me = WindowsIdentity.GetCurrent()) sid = me.User.Value;
                string name = "OneMoreTurn-Night-" + sid;
                dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true));
                service.Connect();
                dynamic root = service.GetFolder(@"\");
                if (enable)
                {
                    string path = System.Reflection.Assembly.GetExecutingAssembly().Location;
                    string xml = TaskXml(sid, path, DateTime.Now);
                    // TASK_CREATE_OR_UPDATE = 6, TASK_LOGON_INTERACTIVE_TOKEN = 3
                    dynamic task = root.RegisterTask(name, xml, 6, sid, null, 3, null);
                    bool night = Night.InHours(DateTime.Now);
                    if (night)
                    {
                        try { task.Run(null); }
                        catch (Exception err)
                        {
                            MessageBox.Show("每日计划已保存，但今晚的即时启动未完成。\n可双击 OneMoreTurn.exe 手动启动。\n\n" + err.Message,
                                title, MessageBoxButton.OK, MessageBoxImage.Warning);
                            return 1;
                        }
                    }
                    MessageBox.Show((night ? "已启用，并已请求启动今晚的提醒。" : "已启用，今晚 23:00 自动启动。")
                        + "\n\n每天 23:00 至次日 06:00。只在检测到指定游戏时显示。"
                        + "\n请保留当前文件夹。需要停用时，双击“取消每日提醒”。", title);
                }
                else
                {
                    try { root.DeleteTask(name, 0); }
                    catch (Exception ex) when (ex.HResult == unchecked((int)0x80070002)) { }
                    MessageBox.Show("已取消每日自动启动。\n若程序正在运行，可在任务管理器中结束 OneMoreTurn.exe，或等它在早上 06:00 退出。", title);
                }
                return 0;
            }
            catch (Exception e)
            {
                MessageBox.Show("计划任务操作未完成。请检查 Windows 任务计划程序是否可用。\n\n"
                    + e.Message + "\n错误代码 0x" + e.HResult.ToString("X8"), title,
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return 1;
            }
        }
#endif
    }
}
