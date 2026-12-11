/*
┌──────────────────────────────────────────────────────────────┐
│　描   述：批量插入失败时定位对象下标的异常.
│　作   者：Obase开发团队
│　版权所有：武汉乐程软工科技有限公司
│　创建时间：2026-12-11 09:00:00
└──────────────────────────────────────────────────────────────┘
*/

using System;

namespace Obase.Core.Saving
{
    /// <summary>
    ///     批量插入失败时定位对象下标的异常。
    /// </summary>
    public class BatchInsertException : Exception
    {
        /// <summary>
        ///     创建批量插入异常实例。
        /// </summary>
        /// <param name="message">异常消息。</param>
        /// <param name="objectIndex">发生失败的对象在批次中的下标,未知时为-1。</param>
        /// <param name="innerException">内部异常。</param>
        public BatchInsertException(string message, int objectIndex = -1, Exception innerException = null)
            : base(message, innerException)
        {
            ObjectIndex = objectIndex;
        }

        /// <summary>
        ///     获取发生失败的对象在批次中的下标,未知时为-1。
        /// </summary>
        public int ObjectIndex { get; }
    }
}
