/*
┌──────────────────────────────────────────────────────────────┐
│　描   述：QuerySql或者ChangeSql的参数化视图.
│　作   者：Obase开发团队
│　版权所有：武汉乐程软工科技有限公司
│　创建时间：2025-7-1 16:57:10
└──────────────────────────────────────────────────────────────┘
*/

using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text;
using Obase.Providers.Sql.SqlObject;

namespace Obase.Providers.Sql
{
    /// <summary>
    ///     QuerySql或者ChangeSql的参数化视图
    /// </summary>
    public class SqlParameterizedView
    {
        /// <summary>
        ///     初始化QuerySql或者ChangeSq
        /// </summary>
        /// <param name="sqlString">Sql语句</param>
        /// <param name="parameters">参数字典</param>
        /// <param name="dataSource">数据源类型</param>
        private SqlParameterizedView(string sqlString, Dictionary<string, object> parameters, EDataSource dataSource)
        {
            SqlString = sqlString;
            Parameters = parameters;
            DataSource = dataSource;
        }

        /// <summary>
        ///     获取Sql语句
        /// </summary>
        public string SqlString { get; }

        /// <summary>
        ///     获取Sql语句所用的参数字典
        /// </summary>
        public Dictionary<string, object> Parameters { get; }

        /// <summary>
        ///     获取数据源类型
        /// </summary>
        public EDataSource DataSource { get; }

        /// <summary>
        ///     获取Sql的简单表示形式：已按数据源将参数替换为对应的SQL字面量，可直接执行。
        ///     注意：该字符串不进行参数化，不应用于拼接不可信的外部输入；需要参数化执行时请使用 <see cref="SqlString"/> 与 <see cref="Parameters"/>。
        /// </summary>
        public string SimpleViewString => ReplaceParameters(SqlString, Parameters, DataSource);

        /// <summary>
        ///     获取QuerySql的参数化视图
        /// </summary>
        /// <param name="querySql">查询用Sql</param>
        /// <param name="dataSource">查询源类型</param>
        /// <returns></returns>
        public static SqlParameterizedView GetSqlParameterizedView(QuerySql querySql, EDataSource dataSource)
        {
            var querySqlStr =
                querySql.ToSql(dataSource, out var parameterList, new SqlParameteredViewParameterCreator());
            var parameters = parameterList.ToDictionary(sqlParameter => sqlParameter.ParameterName,
                sqlParameter => sqlParameter.Value);
            return new SqlParameterizedView(querySqlStr, parameters, dataSource);
        }

        /// <summary>
        ///     获取ChangeSql的参数化视图
        /// </summary>
        /// <param name="changeSql">修改用Sql</param>
        /// <param name="dataSource">查询源类型</param>
        /// <returns></returns>
        public static SqlParameterizedView GetSqlParameterizedView(ChangeSql changeSql, EDataSource dataSource)
        {
            var querySqlStr =
                changeSql.ToSql(dataSource, out var parameterList, new SqlParameteredViewParameterCreator());
            if (changeSql.Source is MonomerSource monomerSource)
                //如果是空字符串 是因为调用了清除Symbol 此时应还原
                if (monomerSource.Symbol != null && string.IsNullOrEmpty(monomerSource.Symbol))
                    monomerSource.ResetSymbol();
            var parameters = parameterList.ToDictionary(sqlParameter => sqlParameter.ParameterName,
                sqlParameter => sqlParameter.Value);
            return new SqlParameterizedView(querySqlStr, parameters, dataSource);
        }

        /// <summary>
        ///     将Sql中的参数占位符一次性替换为对应数据源的SQL字面量，跳过字符串字面量内部的内容。
        /// </summary>
        /// <param name="sql">带参数的Sql语句。</param>
        /// <param name="parameters">参数字典。</param>
        /// <param name="dataSource">数据源类型。</param>
        /// <returns>替换参数后的Sql语句。</returns>
        private static string ReplaceParameters(string sql, Dictionary<string, object> parameters,
            EDataSource dataSource)
        {
            if (string.IsNullOrEmpty(sql) || parameters == null || parameters.Count == 0) return sql;
            //参数名可能是另一个参数名的前缀，按长度降序匹配，确保优先匹配完整的参数名
            var keys = parameters.Keys.OrderByDescending(p => p.Length).ToArray();
            var builder = new StringBuilder(sql.Length);
            var inStringLiteral = false;
            var index = 0;
            while (index < sql.Length)
            {
                var current = sql[index];
                if (current == '\'')
                {
                    builder.Append(current);
                    if (inStringLiteral && index + 1 < sql.Length && sql[index + 1] == '\'')
                    {
                        builder.Append(sql[index + 1]);
                        index += 2;
                        continue;
                    }

                    inStringLiteral = !inStringLiteral;
                    index++;
                    continue;
                }

                if (!inStringLiteral)
                {
                    string matchedKey = null;
                    foreach (var key in keys)
                    {
                        if (string.IsNullOrEmpty(key) || index + key.Length > sql.Length) continue;
                        if (string.CompareOrdinal(sql, index, key, 0, key.Length) == 0)
                        {
                            matchedKey = key;
                            break;
                        }
                    }

                    if (matchedKey != null)
                    {
                        builder.Append(FormatLiteral(parameters[matchedKey], dataSource));
                        index += matchedKey.Length;
                        continue;
                    }
                }

                builder.Append(current);
                index++;
            }

            return builder.ToString();
        }

        /// <summary>
        ///     将参数值格式化为指定数据源的SQL字面量。
        /// </summary>
        /// <param name="value">参数值。</param>
        /// <param name="dataSource">数据源类型。</param>
        /// <returns>可直接嵌入Sql的字面量。</returns>
        private static string FormatLiteral(object value, EDataSource dataSource)
        {
            if (value == null || value is DBNull) return "NULL";
            if (value is bool boolValue)
                return dataSource == EDataSource.PostgreSql
                    ? boolValue ? "TRUE" : "FALSE"
                    : boolValue ? "1" : "0";
            if (value is string stringValue) return FormatStringLiteral(stringValue, dataSource);
            if (value is char charValue) return FormatStringLiteral(charValue.ToString(), dataSource);
            if (value is Guid guidValue) return QuoteLiteral(guidValue.ToString("D").ToUpperInvariant());
            if (value is DateTime dateTime)
                return QuoteLiteral(dateTime.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture));
            if (value is DateTimeOffset dateTimeOffset)
                return QuoteLiteral(dateTimeOffset.ToString("yyyy-MM-dd HH:mm:ss.fff zzz",
                    CultureInfo.InvariantCulture));
            if (value is TimeSpan timeSpan)
                return QuoteLiteral(timeSpan.ToString("c", CultureInfo.InvariantCulture));
            if (value.GetType().IsEnum)
                return Convert.ToString(Convert.ChangeType(value, Enum.GetUnderlyingType(value.GetType())),
                    CultureInfo.InvariantCulture);
            if (value is byte[] bytes)
            {
                var hex = BitConverter.ToString(bytes).Replace("-", string.Empty);
                switch (dataSource)
                {
                    case EDataSource.Sqlite:
                        return $"X'{hex}'";
                    case EDataSource.PostgreSql:
                        return $"'\\x{hex}'";
                    default:
                        return $"0x{hex}";
                }
            }

            if (value is IFormattable formattable) return formattable.ToString(null, CultureInfo.InvariantCulture);
            return FormatStringLiteral(value.ToString(), dataSource);
        }

        /// <summary>
        ///     将字符串格式化为指定数据源的字符串字面量。
        ///     SqlServer使用N前缀保留Unicode字符；MySql额外转义反斜杠与控制字符；单引号统一双写。
        /// </summary>
        /// <param name="value">字符串值。</param>
        /// <param name="dataSource">数据源类型。</param>
        /// <returns>字符串字面量。</returns>
        private static string FormatStringLiteral(string value, EDataSource dataSource)
        {
            var builder = new StringBuilder((value?.Length ?? 0) + 4);
            if (dataSource == EDataSource.SqlServer) builder.Append('N');
            builder.Append('\'');
            if (value != null)
                foreach (var current in value)
                {
                    if (current == '\'')
                    {
                        builder.Append("''");
                    }
                    else if (dataSource == EDataSource.MySql)
                    {
                        switch (current)
                        {
                            case '\\':
                                builder.Append("\\\\");
                                break;
                            case '\0':
                                builder.Append("\\0");
                                break;
                            case '\n':
                                builder.Append("\\n");
                                break;
                            case '\r':
                                builder.Append("\\r");
                                break;
                            case '\u001a':
                                builder.Append("\\Z");
                                break;
                            default:
                                builder.Append(current);
                                break;
                        }
                    }
                    else
                    {
                        builder.Append(current);
                    }
                }

            builder.Append('\'');
            return builder.ToString();
        }

        /// <summary>
        ///     用单引号引用已格式化的字面量文本，并双写其中的单引号。
        /// </summary>
        /// <param name="text">字面量文本。</param>
        /// <returns>加引号后的字面量。</returns>
        private static string QuoteLiteral(string text)
        {
            return "'" + text.Replace("'", "''") + "'";
        }

        /// <summary>
        ///     当前查看用的简易参数
        /// </summary>
        private class SqlParameteredViewParameter : IDataParameter
        {
            /// <summary>
            ///     类型 无需关注
            /// </summary>
            public DbType DbType { get; set; } = default;

            /// <summary>
            ///     参数传入传出的类型 无需关注
            /// </summary>
            public ParameterDirection Direction { get; set; } = default;

            /// <summary>
            ///     是否可空 无需关注
            /// </summary>
            public bool IsNullable { get; } = default;

            /// <summary>
            ///     源列名 无需关注
            /// </summary>
            public string SourceColumn { get; set; } = default;

            /// <summary>
            ///     源版本 无需关注
            /// </summary>
            public DataRowVersion SourceVersion { get; set; } = default;

            /// <summary>
            ///     参数名
            /// </summary>
            public string ParameterName { get; set; }

            /// <summary>
            ///     参数值
            /// </summary>
            public object Value { get; set; }
        }

        /// <summary>
        ///     当前查看用的简易参数构造器
        /// </summary>
        private class SqlParameteredViewParameterCreator : IParameterCreator
        {
            /// <summary>
            ///     构造一个Sql语句参数。
            /// </summary>
            public IDataParameter Create()
            {
                return new SqlParameteredViewParameter();
            }
        }
    }
}
