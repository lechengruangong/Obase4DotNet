/*
┌──────────────────────────────────────────────────────────────┐
│　描   述：配置项登记记录,记录建模器中每一次配置项的登记
│　作   者：Obase开发团队
│　版权所有：武汉乐程软工科技有限公司
│　创建时间：2026-12-5 17:00:00
└──────────────────────────────────────────────────────────────┘
*/

using System;

namespace Obase.Core.Odm.Builder
{
    /// <summary>
    ///     配置项登记记录。
    ///     记录建模人员每调用一次配置入口（Entity、Complex、Association或Association方法）的登记，按登记顺序排列。
    /// </summary>
    public class TypeConfigurationRegistration
    {
        /// <summary>
        ///     初始化TypeConfigurationRegistration类的新实例。
        /// </summary>
        /// <param name="clrType">配置项对应的CLR类型</param>
        /// <param name="entry">配置入口的名称</param>
        /// <param name="sequence">登记序号，从1开始</param>
        internal TypeConfigurationRegistration(Type clrType, string entry, int sequence)
        {
            ClrType = clrType;
            Entry = entry;
            Sequence = sequence;
        }

        /// <summary>
        ///     获取配置项对应的CLR类型。隐式关联块是通过 Association() 方法建立的，没有对应的CLR类型，此属性为null。
        /// </summary>
        public Type ClrType { get; }

        /// <summary>
        ///     获取配置入口的名称，取值为 Entity、Complex、Association 或 Association()。
        /// </summary>
        public string Entry { get; }

        /// <summary>
        ///     获取登记序号，从1开始按登记顺序递增。
        /// </summary>
        public int Sequence { get; }
    }
}
