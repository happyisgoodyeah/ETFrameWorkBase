using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Xml;
using UnityEditor;

namespace ET
{
    public class OnGenerateCSProjectProcessor: AssetPostprocessor
    {
        /// <summary>
        /// 为生成的 C# 工程应用开发设置和热更产物复制规则
        /// </summary>
        public static string OnGeneratedCSProject(string path, string content)
        {
            BuildType buildType = EditorUserBuildSettings.development ? BuildType.Debug : BuildType.Release;
            if (buildType == BuildType.Release)
            {
                content = content.Replace("<Optimize>false</Optimize>", "<Optimize>true</Optimize>");
                content = content.Replace(";DEBUG;", ";");
            }

            if (path.EndsWith("ET.Model.csproj"))
            {
                return GenerateCustomProject(content, "Model");
            }
            
            if (path.EndsWith("ET.Hotfix.csproj"))
            {
                return GenerateCustomProject(content, "Hotfix");
            }

            if (path.EndsWith("ET.ModelView.csproj"))
            {
                return GenerateCustomProject(content, "ModelView");
            }
            if (path.EndsWith("ET.HotfixView.csproj"))
            {
                return GenerateCustomProject(content, "HotfixView");
            }

            return content;
        }

        /// <summary>
        /// 对生成的解决方案文件(.sln)进行处理, 此处主要为了隐藏一些没有作用的C#项目
        /// </summary>
        //public static string OnGeneratedSlnSolution(string _, string content)
        //{
        //    content = Regex.Replace(content, $"Project.*Ignore\\.ET.*\r\nEndProject", string.Empty);
        //    content = Regex.Replace(content, $"Project.*Ignore\\.ET.*\nEndProject", string.Empty);
        //    return content;
        //}

        /// <summary>
        /// 为指定的热更程序集添加编译后复制步骤
        /// </summary>
        static string GenerateCustomProject(string content, string dllName = "")
        {
            XmlDocument doc = new();
            doc.LoadXml(content);
            var newDoc = doc.Clone() as XmlDocument;
            var rootNode = newDoc.GetElementsByTagName("Project")[0];

            // AfterBuild(字符串替换后作用是编译后复制到CodeDir)
            {

                string afterBuild =
                        $"    <Copy SourceFiles=\"$(TargetDir)/$(TargetName).dll\" DestinationFiles=\"$(ProjectDir)/{Define.CodeDir}/$(TargetName).dll.bytes\" ContinueOnError=\"false\" />\n" +
                        $"    <Copy SourceFiles=\"$(TargetDir)/$(TargetName).pdb\" DestinationFiles=\"$(ProjectDir)/{Define.CodeDir}/$(TargetName).pdb.bytes\" ContinueOnError=\"false\" />\n" +
                        $"    <Copy SourceFiles=\"$(TargetDir)/$(TargetName).dll\" DestinationFiles=\"$(ProjectDir)/{Define.BuildOutputDir}/$(TargetName).dll\" ContinueOnError=\"false\" />\n" +
                        $"    <Copy SourceFiles=\"$(TargetDir)/$(TargetName).pdb\" DestinationFiles=\"$(ProjectDir)/{Define.BuildOutputDir}/$(TargetName).pdb\" ContinueOnError=\"false\" />\n";
                switch (dllName)
                {
                    case "Model":
                    case "Hotfix":
                    case "HotfixView":
                    case "ModelView":
                    {
                        var target = newDoc.CreateElement("Target", newDoc.DocumentElement.NamespaceURI);
                        target.SetAttribute("Name", "AfterBuild");
                        target.InnerXml = afterBuild;
                        rootNode.AppendChild(target);
                        break;
                    }
                }
            }

            using StringWriter sw = new();
            using XmlTextWriter tx = new(sw);
            tx.Formatting = Formatting.Indented;
            newDoc.WriteTo(tx);
            tx.Flush();
            return sw.GetStringBuilder().ToString();
        }
    }
}