/*
┌──────────────────────────────────────────────────────────────┐
│　描   述：ODM验证器,用于验证ODM的合法性
│　作   者：Obase开发团队
│　版权所有：武汉乐程软工科技有限公司
│　创建时间：2026-9-20 16:38:11
└──────────────────────────────────────────────────────────────┘
*/

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Obase.Core.Odm.Builder;
using Obase.Core.Odm.Builder.ImplicitAssociationConfigor;

namespace Obase.Core.Odm
{
    /// <summary>
    ///     ODM验证器,用于验证ODM的合法性
    /// </summary>
    public abstract class OdmValidator
    {
        /// <summary>
        ///     进行验证,返回验证结果
        /// </summary>
        /// <returns>验证结果 未通过时为完整性检查错误信息 通过时为完整模型信息</returns>
        public ValidationResult Validate()
        {
            //创建模型建造器
            var modelBuilder = new ModelBuilder(null);
            //创建模型配置
            CreateModel(modelBuilder);
            //强制开启完整性检查
            modelBuilder.HasIntegrityCheck(true);
            //在建造模型之前生成配置项快照 保证完整性检查未通过时也能审阅配置
            var configuration = modelBuilder.CreateConfigurationSnapshot();
            try
            {
                //开始创建模型
                var model = modelBuilder.Build();
                //使用模型查看器输出模型信息
                var message = ObjectDataModelViewer.GetFullObjectDataModelMappingView(model);

                return new ValidationResult
                {
                    IsValid = true,
                    Message = message.ToString(),
                    Model = model,
                    Configuration = configuration
                };
            }
            catch (IntegrityCheckFailException exception)
            {
                var messageBuilder = new StringBuilder();
                //遍历错误信息字典 生成错误信息
                foreach (var errMessage in exception.ErrorMessageDictionary)
                {
                    //类型名称和此类型下的错误个数
                    messageBuilder.Append($"类型{errMessage.Key}存在{errMessage.Value.Count}个完整性检查错误:").AppendLine();
                    //遍历此类型下的所有错误信息 依次输出
                    var seq = 1;
                    foreach (var message in errMessage.Value)
                        messageBuilder.Append($"{seq++}. {message}").AppendLine();
                    //类型之间空一行 便于查看
                    messageBuilder.AppendLine();
                }

                return new ValidationResult
                {
                    IsValid = false,
                    Message = messageBuilder.ToString(),
                    Configuration = configuration
                };
            }
        }

        /// <summary>
        ///     使用指定的建模器创建对象数据模型
        /// </summary>
        /// <param name="modelBuilder">对象数据模型建造器</param>
        protected abstract void CreateModel(ModelBuilder modelBuilder);

        /// <summary>
        ///     验证结果
        /// </summary>
        public class ValidationResult
        {
            /// <summary>
            ///     是否验证通过
            /// </summary>
            public bool IsValid { get; internal set; }

            /// <summary>
            ///     验证结果信息
            /// </summary>
            public string Message { get; internal set; }

            /// <summary>
            ///     验证通过时生成的对象数据模型；验证未通过时为null。
            ///     可用于审阅模型的类型、元素与映射信息。
            /// </summary>
            public ObjectDataModel Model { get; internal set; }

            /// <summary>
            ///     验证时建模器的配置项快照。
            ///     无论验证是否通过都会提供，可用于审阅配置项是否存在重复、互相覆盖或被忽略的情况。
            /// </summary>
            public ModelConfigurationSnapshot Configuration { get; internal set; }

            /// <summary>
            ///     以 JSON 形式输出验证结果摘要
            ///     摘要只保留需要优先处理的内容：是否通过、消息首行、模型规模、配置项快照中的重复/冗余统计以及问题列表
            /// </summary>
            /// <returns>JSON 格式的结果摘要</returns>
            public override string ToString()
            {
                var builder = new StringBuilder(512);
                builder.Append('{').AppendLine();
                builder.Append("  \"isValid\": ").Append(IsValid ? "true" : "false").Append(',').AppendLine();
                builder.Append("  \"message\": ");
                AppendJsonString(builder, SummarizeMessage(Message));
                builder.Append(',').AppendLine();

                //模型摘要 验证未通过时模型为null
                builder.Append("  \"model\": ");
                if (Model == null)
                {
                    builder.Append("null");
                }
                else
                {
                    var entityTypes = Model.Types.OfType<EntityType>().ToList();
                    builder.Append('{').AppendLine();
                    builder.Append("    \"types\": ").Append(Model.Types.Count).Append(',').AppendLine();
                    builder.Append("    \"entityTypes\": ").Append(entityTypes.Count).Append(',').AppendLine();
                    builder.Append("    \"complexTypes\": ").Append(Model.Types.OfType<ComplexType>().Count()).Append(',')
                        .AppendLine();
                    builder.Append("    \"associationTypes\": ").Append(Model.Types.OfType<AssociationType>().Count())
                        .Append(',').AppendLine();
                    builder.Append("    \"elements\": ").Append(Model.Types.Sum(p => p.Elements.Count)).Append(',')
                        .AppendLine();
                    builder.Append("    \"associationReferences\": ")
                        .Append(entityTypes.Sum(p => p.Elements.OfType<AssociationReference>().Count())).AppendLine();
                    builder.Append("  }");
                }

                builder.Append(',').AppendLine();

                //配置项快照摘要 无论验证是否通过都有
                builder.Append("  \"configuration\": ");
                if (Configuration == null)
                {
                    builder.Append("null");
                }
                else
                {
                    builder.Append('{').AppendLine();
                    builder.Append("    \"typeConfigurations\": ").Append(Configuration.TypeConfigurations.Count).Append(',')
                        .AppendLine();
                    builder.Append("    \"registrations\": ").Append(Configuration.Registrations.Count).Append(',')
                        .AppendLine();
                    builder.Append("    \"implicitAssociationBlocks\": ")
                        .Append(Configuration.ImplicitAssociationConfigurators.Count).Append(',').AppendLine();
                    builder.Append("    \"duplicateImplicitAssociations\": ").Append(CountDuplicateImplicitAssociations())
                        .Append(',').AppendLine();
                    builder.Append("    \"ignoredTypes\": ").Append(Configuration.IgnoredTypes.Count).Append(',')
                        .AppendLine();
                    builder.Append("    \"ignoredAndConfigured\": ").Append(CountIgnoredAndConfigured()).AppendLine();
                    builder.Append("  }");
                }

                builder.Append(',').AppendLine();

                //问题列表 按优先处理的顺序输出
                builder.Append("  \"issues\": [");
                var issues = CollectIssues();
                if (issues.Count == 0)
                {
                    builder.Append(']');
                }
                else
                {
                    builder.AppendLine();
                    for (var i = 0; i < issues.Count; i++)
                    {
                        builder.Append("    ");
                        AppendJsonString(builder, issues[i]);
                        if (i < issues.Count - 1) builder.Append(',');
                        builder.AppendLine();
                    }

                    builder.Append("  ]");
                }

                builder.AppendLine();
                builder.Append('}');
                return builder.ToString();
            }

            /// <summary>
            ///     统计端标签重复的隐式关联块数量
            /// </summary>
            private int CountDuplicateImplicitAssociations()
            {
                if (Configuration == null) return 0;
                var tags = new Dictionary<string, int>();
                foreach (var configurator in Configuration.ImplicitAssociationConfigurators)
                {
                    //端数不足两个的块在建造时会报错 不计入重复统计
                    if (configurator.EndCount < 2) continue;
                    var tag = SafeEndsTag(configurator);
                    if (string.IsNullOrEmpty(tag)) continue;
                    tags[tag] = tags.TryGetValue(tag, out var count) ? count + 1 : 1;
                }

                return tags.Values.Count(p => p > 1);
            }

            /// <summary>
            ///     统计既在忽略名单中又被配置的类型数量
            /// </summary>
            private int CountIgnoredAndConfigured()
            {
                if (Configuration == null) return 0;
                return Configuration.IgnoredTypes.Count(p => Configuration.TypeConfigurations.ContainsKey(p));
            }

            /// <summary>
            ///     收集需要优先处理的问题
            /// </summary>
            private List<string> CollectIssues()
            {
                var issues = new List<string>();
                //验证未通过时先报完整性检查的第一条错误
                if (!IsValid)
                {
                    var firstLine = FirstLine(Message);
                    if (!string.IsNullOrEmpty(firstLine)) issues.Add($"完整性检查未通过: {firstLine}");
                }

                if (Configuration != null)
                {
                    //同一类型被重复登记
                    foreach (var group in Configuration.Registrations.Where(p => p.ClrType != null)
                                 .GroupBy(p => p.ClrType).Where(p => p.Count() > 1))
                        issues.Add($"重复登记: {group.Key.Name} 被登记 {group.Count()} 次");

                    //同一类型从不同入口登记 后写的配置项覆盖了先写的
                    foreach (var group in Configuration.Registrations.Where(p => p.ClrType != null)
                                 .GroupBy(p => p.ClrType)
                                 .Where(p => p.Select(r => r.Entry).Distinct().Count() > 1))
                        issues.Add(
                            $"入口混用: {group.Key.Name} 的配置入口出现了 {string.Join("/", group.Select(r => r.Entry).Distinct())}");

                    //同一组关联端配置了多个隐式关联块
                    foreach (var group in Configuration.ImplicitAssociationConfigurators
                                 .Where(p => p.EndCount >= 2)
                                 .GroupBy(SafeEndsTag).Where(p => p.Key != null && p.Count() > 1))
                        issues.Add($"隐式关联重复: 端标签 {group.Key} 共有 {group.Count()} 块");

                    //类型既被忽略又被配置 配置实际不会生效
                    foreach (var type in Configuration.IgnoredTypes.Where(p => Configuration.TypeConfigurations.ContainsKey(p)))
                        issues.Add($"配置被忽略覆盖: {type.Name} 既被Ignore又被配置");
                }

                //模型建成后找没有被任何实体导航使用的关联型
                if (Model != null)
                {
                    var referencedTypes = new HashSet<Type>();
                    foreach (var entityType in Model.Types.OfType<EntityType>())
                    foreach (var reference in entityType.Elements.OfType<AssociationReference>())
                        if (reference.AssociationType != null)
                            referencedTypes.Add(reference.AssociationType.ClrType);

                    foreach (var associationType in Model.Types.OfType<AssociationType>())
                        if (!referencedTypes.Contains(associationType.ClrType))
                            issues.Add($"孤儿关联型: {associationType.Name} 未被任何实体型的关联引用使用");
                }

                return issues;
            }

            /// <summary>
            ///     安全地获取隐式关联建造器的端标签
            /// </summary>
            private static string SafeEndsTag(AssociationConfiguratorBuilder configurator)
            {
                try
                {
                    return configurator.EndsTag;
                }
                catch (Exception)
                {
                    return null;
                }
            }

            /// <summary>
            ///     取消息的首行
            /// </summary>
            private static string FirstLine(string message)
            {
                if (string.IsNullOrEmpty(message)) return string.Empty;
                var index = message.IndexOf('\n');
                var line = index < 0 ? message : message.Substring(0, index);
                return line.TrimEnd('\r').Trim();
            }

            /// <summary>
            ///     摘要消息 只保留首行 过长时截断
            /// </summary>
            private static string SummarizeMessage(string message)
            {
                if (string.IsNullOrEmpty(message)) return string.Empty;
                var lines = message.Replace("\r\n", "\n").Split('\n');
                var first = lines[0].Trim();
                if (first.Length > 200) first = first.Substring(0, 200) + "…";
                return lines.Length > 1 ? $"{first} …（共{lines.Length}行）" : first;
            }

            /// <summary>
            ///     追加 JSON 字符串 对引号 反斜杠 换行与控制字符进行转义
            /// </summary>
            private static void AppendJsonString(StringBuilder builder, string value)
            {
                builder.Append('"');
                if (!string.IsNullOrEmpty(value))
                    foreach (var ch in value)
                        switch (ch)
                        {
                            case '"':
                                builder.Append("\\\"");
                                break;
                            case '\\':
                                builder.Append("\\\\");
                                break;
                            case '\n':
                                builder.Append("\\n");
                                break;
                            case '\r':
                                builder.Append("\\r");
                                break;
                            case '\t':
                                builder.Append("\\t");
                                break;
                            default:
                                if (ch < ' ') builder.Append("\\u").Append(((int)ch).ToString("x4"));
                                else builder.Append(ch);
                                break;
                        }

                builder.Append('"');
            }
        }
    }
}