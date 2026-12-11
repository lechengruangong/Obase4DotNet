/*
┌──────────────────────────────────────────────────────────────┐
│　描   述：批量插入的结果.
│　作   者：Obase开发团队
│　版权所有：武汉乐程软工科技有限公司
│　创建时间：2026-12-11 09:00:00
└──────────────────────────────────────────────────────────────┘
*/

using System;
using System.Collections.Generic;

namespace Obase.Core.Saving
{
    /// <summary>
    ///     批量插入的结果:受影响行数与取回的标识。
    /// </summary>
    public sealed class BatchInsertResult
    {
        /// <summary>
        ///     创建批量插入结果实例。
        /// </summary>
        /// <param name="affectedCount">受影响的行数。</param>
        public BatchInsertResult(int affectedCount) : this(affectedCount, null)
        {
        }

        /// <summary>
        ///     创建批量插入结果实例。
        /// </summary>
        /// <param name="affectedCount">受影响的行数。</param>
        /// <param name="identities">取回的标识(按插入顺序),未取回时为空集合。</param>
        public BatchInsertResult(int affectedCount, IReadOnlyList<object> identities)
        {
            AffectedCount = affectedCount;
            Identities = identities ?? Array.Empty<object>();
        }

        /// <summary>
        ///     获取受影响的行数。
        /// </summary>
        public int AffectedCount { get; }

        /// <summary>
        ///     获取取回的标识(按插入顺序)。未取回时为空集合。
        /// </summary>
        public IReadOnlyList<object> Identities { get; }

        /// <summary>
        ///     获取一个空结果。
        /// </summary>
        public static BatchInsertResult Empty => new BatchInsertResult(0);

        /// <summary>
        ///     累加两个批量插入结果。
        /// </summary>
        /// <param name="left">左操作数。</param>
        /// <param name="right">右操作数。</param>
        /// <returns>累加后的结果。</returns>
        public static BatchInsertResult operator +(BatchInsertResult left, BatchInsertResult right)
        {
            if (left == null) return right ?? Empty;
            if (right == null) return left;

            var affected = left.AffectedCount + right.AffectedCount;
            if (left.Identities.Count == 0) return new BatchInsertResult(affected, right.Identities);
            if (right.Identities.Count == 0) return new BatchInsertResult(affected, left.Identities);

            var identities = new List<object>(left.Identities.Count + right.Identities.Count);
            identities.AddRange(left.Identities);
            identities.AddRange(right.Identities);
            return new BatchInsertResult(affected, identities);
        }
    }
}
