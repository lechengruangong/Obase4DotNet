/*
┌──────────────────────────────────────────────────────────────┐
│　描   述：批量插入的选项.
│　作   者：Obase开发团队
│　版权所有：武汉乐程软工科技有限公司
│　创建时间：2026-12-11 09:00:00
└──────────────────────────────────────────────────────────────┘
*/

namespace Obase.Core.Saving
{
    /// <summary>
    ///     批量插入的选项。
    /// </summary>
    public class BatchInsertOptions
    {
        /// <summary>
        ///     每一条插入语句允许的最大行数。小于等于0时按数据源默认值分块。
        /// </summary>
        public int MaxRowsPerStatement { get; set; }

        /// <summary>
        ///     自增标识的取回方式。默认不取回也不回填。
        /// </summary>
        public EIdentityRetrieval IdentityRetrieval { get; set; } = EIdentityRetrieval.None;

        /// <summary>
        ///     获取一份默认选项:不限制每语句行数,不取回标识。
        /// </summary>
        public static BatchInsertOptions Default => new BatchInsertOptions();
    }
}
