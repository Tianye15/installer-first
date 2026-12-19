using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace InstallerFirst
{
    /// <summary>
    /// 游戏适配档案（game.profile.json）：一个游戏专属安装器的全部可配置常量。
    /// 只要改这一个文件，就能把通用安装器模板套到新游戏上。
    /// </summary>
    public class GameProfile
    {
        public string installerName { get; set; } = "Mod 安装器";
        public string gameName { get; set; } = "";
        public string gameExe { get; set; } = "";
        public string gameProcess { get; set; } = "";

        /// <summary>Steam AppID（可选）；用于读取 appmanifest_<id>.acf 定位安装目录</summary>
        public string steamAppId { get; set; } = "";
        /// <summary>steamapps\common 下的文件夹名（可选，Steam 自动检测的兜底）</summary>
        public string steamInstallDir { get; set; } = "";

        public string toolName { get; set; } = "配套工具";
        public string toolExe { get; set; } = "Trainer.exe";
        public string toolProcess { get; set; } = "Trainer";

        /// <summary>允许写入游戏目录的相对目录（以 / 结尾）</summary>
        public List<string> allowedDirs { get; set; } = new List<string> { "BepInEx/", "dotnet/" };
        /// <summary>允许写入游戏根目录的文件名</summary>
        public List<string> allowedFiles { get; set; } = new List<string> { "winhttp.dll", "doorstop_config.ini", ".doorstop_version", "changelog.txt" };
        /// <summary>覆盖模式：允许修改但必须先备份、卸载时还原的游戏本体相对路径</summary>
        public List<string> overlayFiles { get; set; } = new List<string>();

        /// <summary>卸载清理允许的目录前缀（例如 BepInEx/）</summary>
        public List<string> cleanupPrefixes { get; set; } = new List<string> { "BepInEx/" };
        /// <summary>卸载清理允许的游戏根目录通配模式（只支持根目录，例如 preloader_*.log）</summary>
        public List<string> cleanupRootPatterns { get; set; } = new List<string> { "preloader_*.log" };

        /// <summary>插件目录相对路径（用于“是否还有其它插件”判断，避免误删运行期生成物）</summary>
        public string pluginsDirRel { get; set; } = "BepInEx/plugins";
        /// <summary>插件配置文件相对路径（可选，仅有该配置时同步 SharedDir）</summary>
        public string pluginCfgRel { get; set; } = "";
        /// <summary>状态行里显示的运行环境名称</summary>
        public string runtimeLabel { get; set; } = "运行环境";
        /// <summary>运行环境已安装的标记文件（相对游戏目录）</summary>
        public string runtimeMarkerRel { get; set; } = "BepInEx/core/BepInEx.Unity.IL2CPP.dll";

        /// <summary>未指定工具目录时的默认值，支持 %ENV%</summary>
        public string defaultToolDir { get; set; } = "";
        /// <summary>安装器所在目录不可写时，%LOCALAPPDATA% 下的回退目录名</summary>
        public string installerDataFallback { get; set; } = "InstallerFirst";

        /// <summary>启动游戏的 Steam URI 模板（可选，例如 steam://rungameid/2904000）</summary>
        public string steamLaunchUri { get; set; } = "";

        public static GameProfile Load(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                throw new FileNotFoundException("找不到游戏适配档案 game.profile.json：" + path);
            var opt = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                ReadCommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true
            };
            var p = JsonSerializer.Deserialize<GameProfile>(File.ReadAllText(path, Encoding.UTF8), opt);
            if (p == null) throw new InvalidDataException("game.profile.json 为空或格式不对");
            p.NormalizeAndValidate();
            return p;
        }

        public void NormalizeAndValidate()
        {
            installerName = string.IsNullOrWhiteSpace(installerName) ? "Mod 安装器" : installerName.Trim();
            gameName = (gameName ?? "").Trim();
            gameExe = (gameExe ?? "").Trim();
            gameProcess = string.IsNullOrWhiteSpace(gameProcess)
                ? Path.GetFileNameWithoutExtension(gameExe)
                : gameProcess.Trim();
            if (string.IsNullOrWhiteSpace(gameName)) throw new InvalidDataException("game.profile.json 缺少 gameName");
            if (string.IsNullOrWhiteSpace(gameExe)) throw new InvalidDataException("game.profile.json 缺少 gameExe");
            if (string.IsNullOrWhiteSpace(gameProcess)) throw new InvalidDataException("game.profile.json 缺少 gameProcess");

            if (allowedDirs == null) allowedDirs = new List<string>();
            if (allowedFiles == null) allowedFiles = new List<string>();
            if (overlayFiles == null) overlayFiles = new List<string>();
            if (cleanupPrefixes == null) cleanupPrefixes = new List<string>();
            if (cleanupRootPatterns == null) cleanupRootPatterns = new List<string>();
            for (int i = 0; i < allowedDirs.Count; i++) allowedDirs[i] = allowedDirs[i].Replace('\\', '/').TrimStart('/').TrimEnd('/') + "/";
            for (int i = 0; i < cleanupPrefixes.Count; i++) cleanupPrefixes[i] = cleanupPrefixes[i].Replace('\\', '/').TrimStart('/').TrimEnd('/') + "/";
            allowedFiles = allowedFiles.ConvertAll(x => (x ?? "").Replace('\\', '/').TrimStart('/'));
            overlayFiles = overlayFiles.ConvertAll(x => (x ?? "").Replace('\\', '/').TrimStart('/'));
            cleanupRootPatterns = cleanupRootPatterns.ConvertAll(x => (x ?? "").Trim());
            pluginsDirRel = (pluginsDirRel ?? "").Replace('\\', '/').Trim('/');
            pluginCfgRel = (pluginCfgRel ?? "").Replace('/', '\\').TrimStart('\\');
            runtimeMarkerRel = (runtimeMarkerRel ?? "").Replace('/', '\\').TrimStart('\\');
            toolName = string.IsNullOrWhiteSpace(toolName) ? "配套工具" : toolName.Trim();
            runtimeLabel = string.IsNullOrWhiteSpace(runtimeLabel) ? "运行环境" : runtimeLabel.Trim();
            if (string.IsNullOrWhiteSpace(installerDataFallback)) installerDataFallback = "InstallerFirst";
        }
    }
}
