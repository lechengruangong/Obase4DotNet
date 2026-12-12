/*
┌──────────────────────────────────────────────────────────────┐
│　描   述：批量插入的分块规则.
│　作   者：Obase开发团队
│　版权所有：武汉乐程软工科技有限公司
│　创建时间：2026-12-11 09:00:00
└──────────────────────────────────────────────────────────────┘
*/

using System;

namespace Obase.Providers.Sql.Common
{
    /// <summary>
    ///     批量插入的分块规则:按数据源的参数上限与单语句默认行数上限计算每语句行数。
    /// </summary>
    public static class BatchInsertChunkSizeResolver
    {
        /// <summary>
        ///     获取数据源单条语句的参数个数上限(已留安全余量)。
        /// </summary>
        /// <param name="sourceType">数据源类型。</param>
        /// <returns>参数个数上限。</returns>
        public static int ParameterLimit(EDataSource sourceType)
        {
            switch (sourceType)
            {
                case EDataSource.SqlServer:
                    //硬上限2100
                    return 2000;
                case EDataSource.Sqlite:
                    //旧版SQLITE_MAX_VARIABLE_NUMBER为999
                    return 900;
                case EDataSource.MySql:
                case EDataSource.PostgreSql:
                    //上限65535
                    return 60000;
                default:
                    return 900;
            }
        }

        /// <summary>
        ///     获取数据源单条语句的默认行数上限。
        /// </summary>
        /// <param name="sourceType">数据源类型。</param>
        /// <returns>默认行数上限。</returns>
        public static int DefaultRowsPerStatement(EDataSource sourceType)
        {
            switch (sourceType)
            {
                case EDataSource.MySql:
                case EDataSource.PostgreSql:
                case EDataSource.SqlServer:
                    return 1000;
                case EDataSource.Sqlite:
                    return 500;
                default:
                    return 500;
            }
        }

        /// <summary>
        ///     计算每语句行数。
        /// </summary>
        /// <param name="sourceType">数据源类型。</param>
        /// <param name="columnCount">每行参数(列)个数。</param>
        /// <param name="userLimit">用户指定的每语句行数上限,小于等于0表示按默认值。</param>
        /// <returns>每语句行数(不小于1)。</returns>
        public static int Resolve(EDataSource sourceType, int columnCount, int userLimit)
        {
            var byParameter = Math.Max(1, ParameterLimit(sourceType) / Math.Max(1, columnCount));
            var rows = Math.Min(byParameter, DefaultRowsPerStatement(sourceType));
            if (userLimit > 0) rows = Math.Min(rows, userLimit);
            return Math.Max(1, rows);
        }
    }
}
