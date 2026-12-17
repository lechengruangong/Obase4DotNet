/*
┌──────────────────────────────────────────────────────────────┐
│　描   述：批量插入的自增标识取回策略.
│　作   者：Obase开发团队
│　版权所有：武汉乐程软工科技有限公司
│　创建时间：2026-12-11 09:00:00
└──────────────────────────────────────────────────────────────┘
*/

using System;
using System.Collections.Generic;
using Obase.Core.Common;

namespace Obase.Providers.Sql.Common
{
    /// <summary>
    ///     批量插入的自增标识取回策略:按数据源选择精确取回、首行反推或逐行取回。
    /// </summary>
    internal static class IdentityRetriever
    {
        /// <summary>
        ///     指示数据源是否支持在插入语句中精确取回标识(OUTPUT/RETURNING)。
        /// </summary>
        /// <param name="sourceType">数据源类型。</param>
        /// <returns>支持时为true。</returns>
        internal static bool SupportsExact(EDataSource sourceType)
        {
            return sourceType == EDataSource.SqlServer || sourceType == EDataSource.PostgreSql ||
                   sourceType == EDataSource.Sqlite;
        }

        /// <summary>
        ///     指示数据源是否支持按末行标识反推区间。
        /// </summary>
        /// <param name="sourceType">数据源类型。</param>
        /// <returns>支持时为true。</returns>
        internal static bool SupportsArithmetic(EDataSource sourceType)
        {
            switch (sourceType)
            {
                case EDataSource.MySql:
                case EDataSource.SqlServer:
                case EDataSource.PostgreSql:
                case EDataSource.Sqlite:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        ///     指示数据源是否支持把逐行插入与逐行取标识串成一条命令。
        ///     SqlServer的OUTPUT是INSERT的子句,无法串成独立语句。
        /// </summary>
        /// <param name="sourceType">数据源类型。</param>
        /// <returns>支持时为true。</returns>
        internal static bool SupportsPerRowInCommand(EDataSource sourceType)
        {
            return sourceType == EDataSource.MySql || sourceType == EDataSource.PostgreSql ||
                   sourceType == EDataSource.Sqlite;
        }

        /// <summary>
        ///     获取取末行标识的标量查询语句。
        ///     注意:SqlServer使用SCOPE_IDENTITY()而不是@@IDENTITY,避免触发器污染。
        /// </summary>
        /// <param name="sourceType">数据源类型。</param>
        /// <returns>取末行标识的查询语句。</returns>
        internal static string LastIdentitySql(EDataSource sourceType)
        {
            switch (sourceType)
            {
                case EDataSource.SqlServer:
                    return "SELECT SCOPE_IDENTITY()";
                case EDataSource.PostgreSql:
                    return "SELECT lastval()";
                case EDataSource.Sqlite:
                    return "SELECT last_insert_rowid()";
                case EDataSource.MySql:
                    return "SELECT LAST_INSERT_ID()";
                default:
                    throw new ArgumentOutOfRangeException(nameof(sourceType), $"不支持的数据源{sourceType}");
            }
        }

        /// <summary>
        ///     获取PerRow形态下每一行插入后紧跟的取标识语句。
        /// </summary>
        /// <param name="sourceType">数据源类型。</param>
        /// <returns>取标识语句,不支持时返回null。</returns>
        internal static string PerRowIdentitySql(EDataSource sourceType)
        {
            switch (sourceType)
            {
                case EDataSource.MySql:
                    return ";SELECT LAST_INSERT_ID();";
                case EDataSource.PostgreSql:
                    return ";SELECT lastval();";
                case EDataSource.Sqlite:
                    return ";SELECT last_insert_rowid();";
                default:
                    return null;
            }
        }

        /// <summary>
        ///     把数据库返回的标识转换为键属性的类型。
        /// </summary>
        /// <param name="value">数据库返回的标识。</param>
        /// <param name="keyType">键属性的类型。</param>
        /// <returns>转换后的标识。</returns>
        internal static object Convert(object value, Type keyType)
        {
            if (value == null || value == DBNull.Value) return null;
            return keyType == null ? value : Utils.ConvertDbValue(value, keyType);
        }

        /// <summary>
        ///     按末行标识与插入行数反推整批标识。
        ///     MySql的LAST_INSERT_ID()返回首行,其余数据源返回末行。
        /// </summary>
        /// <param name="sourceType">数据源类型。</param>
        /// <param name="lastIdentity">取回的标识。</param>
        /// <param name="count">本次实际插入的行数。</param>
        /// <param name="keyType">键属性的类型。</param>
        /// <returns>按插入顺序排列的标识集合。</returns>
        internal static List<object> BuildByArithmetic(EDataSource sourceType, object lastIdentity, int count,
            Type keyType)
        {
            var identities = new List<object>(count);
            if (count <= 0) return identities;
            if (lastIdentity == null || lastIdentity == DBNull.Value) return identities;

            var last = System.Convert.ToInt64(lastIdentity);
            if (sourceType == EDataSource.MySql)
                //返回首行 [last, last + N - 1]
                for (var i = 0; i < count; i++)
                    identities.Add(Convert(last + i, keyType));
            else
                //返回末行 [last - N + 1, last]
                for (var i = 0; i < count; i++)
                    identities.Add(Convert(last - (count - 1) + i, keyType));

            return identities;
        }
    }
}
