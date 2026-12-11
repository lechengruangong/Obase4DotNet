/*
┌──────────────────────────────────────────────────────────────┐
│　描   述：批量插入的列定义.
│　作   者：Obase开发团队
│　版权所有：武汉乐程软工科技有限公司
│　创建时间：2026-12-11 09:00:00
└──────────────────────────────────────────────────────────────┘
*/

using System;

namespace Obase.Core.Saving
{
    /// <summary>
    ///     批量插入的列定义:目标字段名与取值方法。
    /// </summary>
    public sealed class BatchInsertColumn
    {
        /// <summary>
        ///     创建批量插入的列定义。
        /// </summary>
        /// <param name="targetField">目标字段名。</param>
        /// <param name="valueGetter">从对象上取该列值的方法。</param>
        public BatchInsertColumn(string targetField, Func<object, object> valueGetter)
        {
            TargetField = targetField;
            ValueGetter = valueGetter;
        }

        /// <summary>
        ///     获取目标字段名。
        /// </summary>
        public string TargetField { get; }

        /// <summary>
        ///     获取从对象上取该列值的方法。
        /// </summary>
        public Func<object, object> ValueGetter { get; }
    }
}
