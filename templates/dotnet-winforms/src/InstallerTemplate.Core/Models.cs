using System;
using System.Collections.Generic;

namespace InstallerFirst
{
    /// <summary>安装包 manifest.json（schema 2）里的一个文件映射：包内 src → 目标目录下 dst</summary>
    public class ManifestFile
    {
        public string src { get; set; }
        public string dst { get; set; }
    }

    /// <summary>安装包清单（manifest.json）</summary>
    public class ModManifest
    {
        public int schema { get; set; }
        public string id { get; set; }
        public string name { get; set; }
        public string version { get; set; }
        public string author { get; set; }
        public string description { get; set; }
        /// <summary>runtime = 运行环境（前置）；mod = 功能 Mod；tool = 配套工具（不放进游戏目录）</summary>
        public string kind { get; set; }
        /// <summary>game = 装进游戏目录；tool = 装进配套工具目录</summary>
        public string target { get; set; }
        public List<string> requires { get; set; }
        public List<ManifestFile> files { get; set; }
        /// <summary>需要顺带创建的目录（相对目标目录）</summary>
        public List<string> directories { get; set; }
        /// <summary>卸载时顺带清理的运行期生成物（相对目标目录，仅限档案白名单内的通配/前缀）</summary>
        public List<string> uninstallCleanup { get; set; }
        /// <summary>未指定工具目录时的默认值（支持 %ENV% 环境变量）</summary>
        public string defaultToolDir { get; set; }
        /// <summary>true = 安装后把插件配置里的 SharedDir 同步为本工具目录</summary>
        public bool syncSharedDir { get; set; }
    }

    /// <summary>Mod 库里扫描到的一个安装包</summary>
    public class PackageInfo
    {
        public ModManifest Manifest { get; set; }
        public string ZipPath { get; set; }
        public string ZipName { get; set; }
        public string ReadError { get; set; }
        public bool Installed { get; set; }
        public string InstalledVersion { get; set; }
        public bool UpdateAvailable { get; set; }
        public bool FilesIntact { get; set; }
        public string StatusText { get; set; }
        public bool StatusOk { get; set; }

        public string KindText
        {
            get
            {
                if (Manifest == null) return "—";
                switch (Manifest.kind)
                {
                    case "runtime": return "运行环境";
                    case "mod": return "Mod";
                    case "tool": return "配套工具";
                    default: return Manifest.kind ?? "—";
                }
            }
        }
    }

    public class InstalledFile
    {
        public string rel { get; set; }        // 相对安装根目录
        public string sha256 { get; set; }     // 安装时写入文件的哈希（卸载时校验，不一致不删）
        public long size { get; set; }
        public string backup { get; set; }     // 安装前已有同名文件时的备份绝对路径（卸载时恢复）
    }

    public class InstalledPackage
    {
        public string id { get; set; }
        public string name { get; set; }
        public string version { get; set; }
        public string kind { get; set; }
        public string target { get; set; }
        public string zipName { get; set; }
        public string installedAt { get; set; }
        public string installDir { get; set; }   // 安装根目录（游戏目录或工具目录）
        public List<string> requires { get; set; }
        public List<string> uninstallCleanup { get; set; }
        public List<InstalledFile> files { get; set; }
        public List<string> createdDirs { get; set; }
    }

    public class InstallerState
    {
        public List<InstalledPackage> packages { get; set; } = new List<InstalledPackage>();
    }

    public class InstallerConfig
    {
        public string gameDir { get; set; }
        public string toolDir { get; set; }
    }

    public class OpResult
    {
        public bool Ok { get; set; }
        public string Message { get; set; }
        public List<string> Details { get; set; } = new List<string>();
        public List<string> Warnings { get; set; } = new List<string>();
    }
}
