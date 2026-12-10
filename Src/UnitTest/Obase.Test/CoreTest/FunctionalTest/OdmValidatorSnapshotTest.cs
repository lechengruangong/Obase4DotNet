/*
┌──────────────────────────────────────────────────────────────┐
│　描   述：验证器的模型与配置项快照测试
│　作   者：Obase开发团队
│　版权所有：武汉乐程软工科技有限公司
│　创建时间：2026-12-5 17:20:00
└──────────────────────────────────────────────────────────────┘
*/

using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using Obase.Core.Odm;
using Obase.Core.Odm.Builder;

namespace Obase.Test.CoreTest.FunctionalTest
{
    /// <summary>
    ///     验证器的模型与配置项快照测试
    ///     用于验证 OdmValidator 在验证后能够提供模型和配置项快照供审阅使用
    /// </summary>
    [TestFixture]
    public class OdmValidatorSnapshotTest
    {
        /// <summary>
        ///     合法模型
        ///     验证通过时应提供模型和配置项快照 ToString 输出结构化的 JSON 摘要
        /// </summary>
        [Test]
        public void Validate_ValidModel_ExposesModelAndConfiguration()
        {
            var result = new ValidModelValidator().Validate();

            Assert.That(result.IsValid, Is.True);
            Assert.That(result.Model, Is.Not.Null);
            Assert.That(result.Configuration, Is.Not.Null);
            //两个实体型配置项
            Assert.That(result.Configuration.TypeConfigurations.Count, Is.EqualTo(2));
            //没有隐式关联
            Assert.That(result.Configuration.ImplicitAssociationConfigurators.Count, Is.EqualTo(0));
            //两条配置项登记记录
            Assert.That(result.Configuration.Registrations.Count, Is.EqualTo(2));
            Assert.That(result.Configuration.Registrations.Select(p => p.Entry), Is.All.EqualTo("Entity"));

            //ToString 输出结构化的 JSON 摘要
            var json = JsonDocument.Parse(result.ToString()).RootElement;
            Assert.That(json.GetProperty("isValid").GetBoolean(), Is.True);
            Assert.That(json.GetProperty("message").GetString(), Is.Not.Empty);
            //两个实体型 没有关联型
            Assert.That(json.GetProperty("model").GetProperty("entityTypes").GetInt32(), Is.EqualTo(2));
            Assert.That(json.GetProperty("model").GetProperty("associationTypes").GetInt32(), Is.EqualTo(0));
            Assert.That(json.GetProperty("configuration").GetProperty("typeConfigurations").GetInt32(), Is.EqualTo(2));
            Assert.That(json.GetProperty("configuration").GetProperty("duplicateImplicitAssociations").GetInt32(),
                Is.EqualTo(0));
            //没有问题
            Assert.That(json.GetProperty("issues").GetArrayLength(), Is.EqualTo(0));
        }

        /// <summary>
        ///     非法模型
        ///     验证未通过时模型为null 但配置项快照仍然可用 ToString 摘要报告完整性检查错误
        /// </summary>
        [Test]
        public void Validate_InvalidModel_StillExposesConfiguration()
        {
            var result = new InvalidModelValidator().Validate();

            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Model, Is.Null);
            Assert.That(result.Configuration, Is.Not.Null);
            Assert.That(result.Configuration.TypeConfigurations.Count, Is.EqualTo(1));
            Assert.That(result.Configuration.Registrations.Count, Is.EqualTo(1));

            //ToString 摘要里包含完整性检查错误 且模型为null
            var json = JsonDocument.Parse(result.ToString()).RootElement;
            Assert.That(json.GetProperty("isValid").GetBoolean(), Is.False);
            Assert.That(json.GetProperty("model").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(json.GetProperty("configuration").GetProperty("typeConfigurations").GetInt32(), Is.EqualTo(1));
            var issues = json.GetProperty("issues");
            Assert.That(issues.GetArrayLength(), Is.GreaterThan(0));
            Assert.That(issues[0].GetString(), Does.Contain("完整性检查未通过"));
        }

        /// <summary>
        ///     配置项快照能反映重复登记 入口覆盖与忽略冲突
        ///     同一类型被重复配置 先用复杂类型入口再用实体型入口 以及既被忽略又被配置的情况
        /// </summary>
        [Test]
        public void Validate_ConfigurationSnapshot_ReportsDuplicateOverwriteAndIgnore()
        {
            //同一类型被重复配置 配置项字典只保留一个配置项 但登记记录能反映出配置了两次
            var repeatResult = new RepeatEntityValidator().Validate();
            Assert.That(repeatResult.Configuration.Registrations.Count(p => p.Entry == "Entity"), Is.EqualTo(2));
            Assert.That(repeatResult.Configuration.Registrations.Select(p => p.Sequence), Is.EqualTo(new[] { 1, 2 }));
            //重复配置后仍然是同一个配置项
            Assert.That(repeatResult.Configuration.TypeConfigurations.Count, Is.EqualTo(1));
            //ToString 摘要能报出重复登记
            var repeatJson = JsonDocument.Parse(repeatResult.ToString()).RootElement;
            Assert.That(repeatJson.GetProperty("configuration").GetProperty("registrations").GetInt32(), Is.EqualTo(2));
            Assert.That(repeatJson.GetProperty("issues").EnumerateArray().Select(p => p.GetString()),
                Has.Some.Contains("重复登记"));

            //同一类型先用复杂类型入口 再用实体型入口配置 后写的配置项会覆盖先写的
            var overwriteResult = new ComplexThenEntityValidator().Validate();
            Assert.That(overwriteResult.Configuration.Registrations.Count, Is.EqualTo(2));
            Assert.That(overwriteResult.Configuration.Registrations[0].Entry, Is.EqualTo("Complex"));
            Assert.That(overwriteResult.Configuration.Registrations[1].Entry, Is.EqualTo("Entity"));
            Assert.That(overwriteResult.Configuration.TypeConfigurations.Count, Is.EqualTo(1));
            //生效的是后写的实体型配置项
            Assert.That(overwriteResult.Configuration.TypeConfigurations.Values.Single(),
                Is.InstanceOf<EntityTypeConfiguration<SnapshotObject>>());

            //类型既被忽略又被配置 配置项实际不会生效
            var ignoredResult = new IgnoredAndConfiguredValidator().Validate();
            Assert.That(ignoredResult.Configuration.IgnoredTypes, Does.Contain(typeof(SnapshotObject)));
            Assert.That(ignoredResult.Configuration.TypeConfigurations.Keys, Does.Contain(typeof(SnapshotObject)));
            //ToString 摘要能报出配置被忽略覆盖
            var ignoredJson = JsonDocument.Parse(ignoredResult.ToString()).RootElement;
            Assert.That(ignoredJson.GetProperty("configuration").GetProperty("ignoredAndConfigured").GetInt32(),
                Is.EqualTo(1));
            Assert.That(ignoredJson.GetProperty("issues").EnumerateArray().Select(p => p.GetString()),
                Has.Some.Contains("配置被忽略覆盖"));
        }

        /// <summary>
        ///     同一组关联端配置了两个隐式关联块
        ///     两个建造器的关联端标签相同 建造后模型里会多出一个没有被任何引用元素使用的关联型
        /// </summary>
        [Test]
        public void Validate_ImplicitAssociationConfiguredTwice_EndsTagDuplicated()
        {
            var result = new DuplicateImplicitAssociationValidator().Validate();

            var builders = result.Configuration.ImplicitAssociationConfigurators;
            Assert.That(builders.Count, Is.EqualTo(2));
            Assert.That(builders.All(p => p.EndCount == 2), Is.True);
            Assert.That(builders[0].EndsTag, Is.EqualTo(builders[1].EndsTag));

            //模型可以正常建造 但会多出一个孤儿关联型
            Assert.That(result.IsValid, Is.True);
            Assert.That(result.Model, Is.Not.Null);
            var associationTypes = result.Model.Types.OfType<AssociationType>().ToList();
            Assert.That(associationTypes.Count, Is.EqualTo(2));

            var usedTypes = result.Model.Types.OfType<EntityType>()
                .SelectMany(p => p.Elements.OfType<AssociationReference>())
                .Select(p => p.AssociationType)
                .ToList();
            //两个关联型中 一个被两处引用元素使用 另一个是孤儿
            Assert.That(usedTypes.Count(p => p == associationTypes[0]), Is.EqualTo(0));
            Assert.That(usedTypes.Count(p => p == associationTypes[1]), Is.EqualTo(2));

            //ToString 摘要能报出隐式关联重复与孤儿关联型
            var json = JsonDocument.Parse(result.ToString()).RootElement;
            Assert.That(json.GetProperty("configuration").GetProperty("duplicateImplicitAssociations").GetInt32(),
                Is.EqualTo(1));
            var issues = json.GetProperty("issues").EnumerateArray().Select(p => p.GetString()).ToList();
            Assert.That(issues, Has.Some.Contains("隐式关联重复"));
            Assert.That(issues, Has.Some.Contains("孤儿关联型"));
        }

        /// <summary>
        ///     测试用的简单对象
        /// </summary>
        public class SnapshotObject
        {
            /// <summary>
            ///     主键
            /// </summary>
            public int Id { get; set; }

            /// <summary>
            ///     名称
            /// </summary>
            public virtual string Name { get; set; }
        }

        /// <summary>
        ///     测试用的没有主键的对象
        /// </summary>
        public class NoKeyObject
        {
            /// <summary>
            ///     名称
            /// </summary>
            public virtual string Name { get; set; }
        }

        /// <summary>
        ///     测试用的客户
        /// </summary>
        public class SnapshotCustomer
        {
            /// <summary>
            ///     主键
            /// </summary>
            public int CustomerId { get; set; }

            /// <summary>
            ///     名称
            /// </summary>
            public virtual string Name { get; set; }

            /// <summary>
            ///     订单
            /// </summary>
            public virtual List<SnapshotOrder> Orders { get; set; }
        }

        /// <summary>
        ///     测试用的订单
        /// </summary>
        public class SnapshotOrder
        {
            /// <summary>
            ///     主键
            /// </summary>
            public int OrderId { get; set; }

            /// <summary>
            ///     标题
            /// </summary>
            public virtual string Title { get; set; }

            /// <summary>
            ///     客户
            /// </summary>
            public virtual SnapshotCustomer Customer { get; set; }
        }

        /// <summary>
        ///     合法模型验证器
        /// </summary>
        private class ValidModelValidator : OdmValidator
        {
            /// <summary>
            ///     创建对象数据模型
            /// </summary>
            protected override void CreateModel(ModelBuilder modelBuilder)
            {
                modelBuilder.Entity<SnapshotObject>().HasKeyAttribute(p => p.Id);
                modelBuilder.Entity<SnapshotCustomer>().HasKeyAttribute(p => p.CustomerId);
            }
        }

        /// <summary>
        ///     非法模型验证器 实体没有主键
        /// </summary>
        private class InvalidModelValidator : OdmValidator
        {
            /// <summary>
            ///     创建对象数据模型
            /// </summary>
            protected override void CreateModel(ModelBuilder modelBuilder)
            {
                modelBuilder.Entity<NoKeyObject>();
            }
        }

        /// <summary>
        ///     重复配置同一类型的验证器
        /// </summary>
        private class RepeatEntityValidator : OdmValidator
        {
            /// <summary>
            ///     创建对象数据模型
            /// </summary>
            protected override void CreateModel(ModelBuilder modelBuilder)
            {
                modelBuilder.Entity<SnapshotObject>().HasKeyAttribute(p => p.Id);
                modelBuilder.Entity<SnapshotObject>();
            }
        }

        /// <summary>
        ///     先用复杂类型入口再用实体型入口配置同一类型的验证器
        /// </summary>
        private class ComplexThenEntityValidator : OdmValidator
        {
            /// <summary>
            ///     创建对象数据模型
            /// </summary>
            protected override void CreateModel(ModelBuilder modelBuilder)
            {
                modelBuilder.Complex<SnapshotObject>();
                modelBuilder.Entity<SnapshotObject>();
            }
        }

        /// <summary>
        ///     既忽略又配置同一类型的验证器
        /// </summary>
        private class IgnoredAndConfiguredValidator : OdmValidator
        {
            /// <summary>
            ///     创建对象数据模型
            /// </summary>
            protected override void CreateModel(ModelBuilder modelBuilder)
            {
                modelBuilder.Ignore<SnapshotObject>();
                modelBuilder.Entity<SnapshotObject>().HasKeyAttribute(p => p.Id);
            }
        }

        /// <summary>
        ///     重复配置隐式关联的验证器
        /// </summary>
        private class DuplicateImplicitAssociationValidator : OdmValidator
        {
            /// <summary>
            ///     创建对象数据模型
            /// </summary>
            protected override void CreateModel(ModelBuilder modelBuilder)
            {
                modelBuilder.Entity<SnapshotCustomer>().HasKeyAttribute(p => p.CustomerId);
                modelBuilder.Entity<SnapshotOrder>().HasKeyAttribute(p => p.OrderId);

                //第一块隐式关联配置
                var first = modelBuilder.Association();
                first.AssociationEnd<SnapshotCustomer>().AssociationReference(p => p.Orders);
                first.AssociationEnd<SnapshotOrder>().AssociationReference(p => p.Customer);

                //第二块隐式关联配置 与第一块完全相同
                var second = modelBuilder.Association();
                second.AssociationEnd<SnapshotCustomer>().AssociationReference(p => p.Orders);
                second.AssociationEnd<SnapshotOrder>().AssociationReference(p => p.Customer);
            }
        }
    }
}
