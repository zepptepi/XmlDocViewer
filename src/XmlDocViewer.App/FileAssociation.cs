using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace XmlDocViewer.App;

/// <summary>
/// Регистрация приложения для открытия XML-файлов в профиле текущего пользователя (HKCU, без прав администратора).
/// Глобальные настройки Windows и системные разделы реестра не изменяются; ассоциация по умолчанию
/// назначается пользователем в средстве выбора приложений Windows.
/// </summary>
public static class FileAssociation
{
    private const string ProgId = "XmlDocViewer.XmlDocument";
    private const string AppName = "XmlDocViewer";
    private const string CapabilitiesPath = @"Software\XmlDocViewer\Capabilities";

    public static string ExecutablePath
    {
        get
        {
            string? exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe)) exe = Process.GetCurrentProcess().MainModule?.FileName;
            return exe ?? "";
        }
    }

    public static bool IsRegistered()
    {
        try
        {
            using var classes = Registry.CurrentUser.OpenSubKey(@"Software\Classes\" + ProgId);
            using var cmd = Registry.CurrentUser.OpenSubKey(@"Software\Classes\" + ProgId + @"\shell\open\command");
            return classes != null && cmd?.GetValue(null) is string s && s.Contains(ExecutablePath, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }

    /// <summary>Регистрирует ProgID, команду открытия и возможности приложения в HKCU. Возвращает true при успехе.</summary>
    public static bool Register(out string error)
    {
        error = "";
        string exe = ExecutablePath;
        if (string.IsNullOrEmpty(exe) || !System.IO.File.Exists(exe))
        {
            error = "Не удалось определить путь к исполняемому файлу приложения.";
            return false;
        }
        try
        {
            using (var prog = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + ProgId))
            {
                prog.SetValue(null, "Документ XML (XmlDocViewer)");
                prog.SetValue("FriendlyTypeName", "Документ XML (XmlDocViewer)");
                prog.SetValue("AlwaysShowExt", "1");
            }
            using (var defIcon = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + ProgId + @"\DefaultIcon"))
            {
                defIcon.SetValue(null, "\"" + exe + "\",0");
            }
            using (var cmd = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + ProgId + @"\shell\open\command"))
            {
                cmd.SetValue(null, "\"" + exe + "\" \"%1\"");
            }
            using (var app = Registry.CurrentUser.CreateSubKey(@"Software\Classes\Applications\" + System.IO.Path.GetFileName(exe)))
            {
                app.SetValue("FriendlyAppName", AppName);
            }
            using (var appCmd = Registry.CurrentUser.CreateSubKey(@"Software\Classes\Applications\" + System.IO.Path.GetFileName(exe) + @"\shell\open\command"))
            {
                appCmd.SetValue(null, "\"" + exe + "\" \"%1\"");
            }
            // Добавляем ProgID в список «Открыть с помощью» для .xml (без изменения выбора пользователя по умолчанию).
            using (var openWith = Registry.CurrentUser.CreateSubKey(@"Software\Classes\.xml\OpenWithProgids"))
            {
                openWith.SetValue(ProgId, Array.Empty<byte>(), RegistryValueKind.None);
            }
            using (var caps = Registry.CurrentUser.CreateSubKey(CapabilitiesPath))
            {
                caps.SetValue("ApplicationName", AppName);
                caps.SetValue("ApplicationDescription", "Просмотр электронных бухгалтерских документов в формате XML");
                caps.SetValue("ApplicationIcon", "\"" + exe + "\",0");
            }
            using (var assoc = Registry.CurrentUser.CreateSubKey(CapabilitiesPath + @"\FileAssociations"))
            {
                assoc.SetValue(".xml", ProgId);
            }
            using (var regApps = Registry.CurrentUser.CreateSubKey(@"Software\RegisteredApplications"))
            {
                regApps.SetValue(AppName, CapabilitiesPath);
            }
            return true;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            error = "Не удалось зарегистрировать приложение в реестре текущего пользователя: " + ex.Message;
            return false;
        }
    }

    public static bool Unregister(out string error)
    {
        error = "";
        try
        {
            Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\" + ProgId, throwOnMissingSubKey: false);
            string exeName = System.IO.Path.GetFileName(ExecutablePath);
            if (!string.IsNullOrEmpty(exeName))
                Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\Applications\" + exeName, throwOnMissingSubKey: false);
            using (var openWith = Registry.CurrentUser.OpenSubKey(@"Software\Classes\.xml\OpenWithProgids", writable: true))
            {
                openWith?.DeleteValue(ProgId, throwOnMissingValue: false);
            }
            using (var regApps = Registry.CurrentUser.OpenSubKey(@"Software\RegisteredApplications", writable: true))
            {
                regApps?.DeleteValue(AppName, throwOnMissingValue: false);
            }
            Registry.CurrentUser.DeleteSubKeyTree(@"Software\XmlDocViewer", throwOnMissingSubKey: false);
            return true;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            error = "Не удалось удалить регистрацию: " + ex.Message;
            return false;
        }
    }
}
