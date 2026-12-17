/*
┌──────────────────────────────────────────────────────────────┐
│　描   述：建模器配置项快照,用于在验证模型后审阅配置是否存在重复或覆盖
│　作   者：Obase开发团队
│　版权所有：武汉乐程软工科技有限公司
│　创建时间：2026-12-5 17:00:00
└──────────────────────────────────────────────────────────────┘
*/

using System;
using System.Collections.Generic;
using Obase.Core.Odm.Builder.ImplicitAssociationConfigor;

namespace Obase.Core.Odm.Builder
{
    /// <summary>
    ///     建模器配置项快照。
    ///     用于在验证模型后审阅配置项是否存在重复、互相覆盖或被忽略的情况。
    ///     快照在建造模型之前生成，因此即使完整性检查未通过也能审阅配置。
    /// </summary>
    public class ModelConfigurationSnapshot
    {
        /// <summary>
        ///     初始化ModelConfigurationSnapshot类的新实例。
        /// </summary>
        /// <param name="typeConfigurations">类型配置项字典的副本</param>
        /// <param name="implicitAssociationConfigurators">隐式关联型配置器的建造器集合</param>
        /// <param name="ignoredTypes">被忽略的类型集合</param>
        /// <param name="registrations">配置项登记记录</param>
        internal ModelConfigurationSnapshot(
            IReadOnlyDictionary<Type, StructuralTypeConfiguration> typeConfigurations,
            IReadOnlyList<AssociationConfiguratorBuilder> implicitAssociationConfigurators,
            IReadOnlyCollection<Type> ignoredTypes,
            IReadOnlyList<TypeConfigurationRegistration> registrations)
        {
            TypeConfigurations = typeConfigurations;
            ImplicitAssociationConfigurators = implicitAssociationConfigurators;
            IgnoredTypes = ignoredTypes;
            Registrations = registrations;
        }

        /// <summary>
        ///     获取类型配置项字典。键为CLR类型，值为该类型的配置项。
        ///     同一类型被多次配置时，此处只会保留最后一次生效的配置项。
        /// </summary>
        public IReadOnlyDictionary<Type, StructuralTypeConfiguration> TypeConfigurations { get; }

        /// <summary>
        ///     获取隐式关联型配置器的建造器集合。每调用一次建模器的Association方法就会新增一个元素。
        ///     同一组关联端类型会生成相同的关联端标签，据此可判断是否存在重复的隐式关联配置。
        /// </summary>
        public IReadOnlyList<AssociationConfiguratorBuilder> ImplicitAssociationConfigurators { get; }

        /// <summary>
        ///     获取被忽略的类型集合。
        /// </summary>
        public IReadOnlyCollection<Type> IgnoredTypes { get; }

        /// <summary>
        ///     获取配置项登记记录，按登记顺序排列。
        ///     用于判断同一类型是否被重复配置，或被后写的配置覆盖。
        /// </summary>
        public IReadOnlyList<TypeConfigurationRegistration> Registrations { get; }
    }
}
