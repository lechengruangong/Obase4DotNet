/*
┌──────────────────────────────────────────────────────────────┐
│　描   述：多行插入Sql对象.
│　作   者：Obase开发团队
│　版权所有：武汉乐程软工科技有限公司
│　创建时间：2026-12-11 09:00:00
└──────────────────────────────────────────────────────────────┘
*/

using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;

namespace Obase.Providers.Sql.SqlObject
{
    /// <summary>
    ///     多行插入Sql对象:一次插入多行(INSERT ... VALUES (...),(...))。
    ///     可选生成SqlServer的OUTPUT INSERTED子句或PostgreSql/Sqlite的RETURNING子句以取回标识。
    /// </summary>
    public class BatchInsertSql : SqlBase
    {
        /// <summary>
        ///     目标表名
        /// </summary>
        private readonly List<string> _columns;

        /// <summary>
        ///     取回标识的列名,null表示不取回
        /// </summary>
        private readonly string _returningColumn;

        /// <summary>
        ///     每行一列一个设值器
        /// </summary>
        private readonly List<IFieldSetter[]> _rows;

        /// <summary>
        ///     目标表名
        /// </summary>
        private readonly string _targetTable;

        /// <summary>
        ///     创建多行插入Sql对象。
        /// </summary>
        /// <param name="targetTable">目标表名。</param>
        /// <param name="columns">字段名集合(不含引用符)。</param>
        /// <param name="rows">每行一列一个设值器。</param>
        /// <param name="returningColumn">取回标识的列名,为null时不取回。</param>
        public BatchInsertSql(string targetTable, IList<string> columns, IList<IFieldSetter[]> rows,
            string returningColumn = null)
        {
            if (string.IsNullOrEmpty(targetTable)) throw new ArgumentException("目标表名不能为空", nameof(targetTable));
            if (columns == null || columns.Count == 0) throw new ArgumentException("字段集合不能为空", nameof(columns));
            if (rows == null || rows.Count == 0) throw new ArgumentException("行集合不能为空", nameof(rows));

            _targetTable = targetTable;
            _columns = columns.ToList();
            _rows = rows.ToList();
            _returningColumn = returningColumn;
            SqlType = ESqlType.Insert;
        }

        /// <summary>
        ///     针对指定的数据源类型，根据查询Sql语句的对象表示法生成Sql语句。
        /// </summary>
        /// <param name="sourceType">数据源类型。</param>
        /// <returns>Sql语句。</returns>
        public override string ToSql(EDataSource sourceType)
        {
            var builder = new StringBuilder(256);
            builder.Append(BuildHead(sourceType));
            builder.Append('(').Append(string.Join(",", _columns.Select(c => QuoteField(c, sourceType)))).Append(')');

            if (IsSqlServerOutput(sourceType)) builder.Append($" OUTPUT INSERTED.{QuoteField(_returningColumn, sourceType)}");

            builder.Append(" VALUES");
            for (var i = 0; i < _rows.Count; i++)
            {
                builder.Append(i == 0 ? "(" : ",(");
                var setters = _rows[i];
                for (var j = 0; j < setters.Length; j++)
                {
                    if (j > 0) builder.Append(',');
                    builder.Append(LiteralValue(setters[j], sourceType));
                }

                builder.Append(')');
            }

            if (IsReturning(sourceType)) builder.Append($" RETURNING {QuoteField(_returningColumn, sourceType)}");

            return builder.ToString();
        }

        /// <summary>
        ///     使用参数化的方式 和 指定的数据源 将Sql对象表示为Sql字符串
        /// </summary>
        /// <param name="sourceType">数据源类型</param>
        /// <param name="sqlParameters">参数列表</param>
        /// <param name="creator">参数构造器</param>
        /// <returns>Sql语句。</returns>
        public override string ToSql(EDataSource sourceType, out List<IDataParameter> sqlParameters,
            IParameterCreator creator)
        {
            var builder = new StringBuilder(256);
            builder.Append(BuildHead(sourceType));
            builder.Append('(').Append(string.Join(",", _columns.Select(c => QuoteField(c, sourceType)))).Append(')');

            if (IsSqlServerOutput(sourceType)) builder.Append($" OUTPUT INSERTED.{QuoteField(_returningColumn, sourceType)}");

            builder.Append(" VALUES");
            sqlParameters = new List<IDataParameter>(_rows.Count * _columns.Count);
            for (var i = 0; i < _rows.Count; i++)
            {
                builder.Append(i == 0 ? "(" : ",(");
                var setters = _rows[i];
                for (var j = 0; j < setters.Length; j++)
                {
                    if (j > 0) builder.Append(',');
                    builder.Append(setters[j].ToString(out var parameter, out _, sourceType, creator));
                    sqlParameters.Add(parameter);
                }

                builder.Append(')');
            }

            if (IsReturning(sourceType)) builder.Append($" RETURNING {QuoteField(_returningColumn, sourceType)}");

            return builder.ToString();
        }

        /// <summary>
        ///     使用参数化的方式 和 默认的数据源 将Sql对象表示为Sql字符串
        /// </summary>
        /// <param name="sqlParameters">参数列表</param>
        /// <param name="creator">参数构造器</param>
        /// <returns>Sql语句。</returns>
        public override string ToSql(out List<IDataParameter> sqlParameters, IParameterCreator creator)
        {
            return ToSql(EDataSource.SqlServer, out sqlParameters, creator);
        }

        /// <summary>
        ///     生成INSERT INTO子句。
        /// </summary>
        /// <param name="sourceType">数据源类型。</param>
        /// <returns>INSERT INTO子句。</returns>
        protected string BuildHead(EDataSource sourceType)
        {
            return $"INSERT INTO {QuoteTable(_targetTable, sourceType)}";
        }

        /// <summary>
        ///     指示是否生成SqlServer的OUTPUT子句。
        /// </summary>
        /// <param name="sourceType">数据源类型。</param>
        /// <returns>需要生成时为true。</returns>
        protected bool IsSqlServerOutput(EDataSource sourceType)
        {
            return !string.IsNullOrEmpty(_returningColumn) && sourceType == EDataSource.SqlServer;
        }

        /// <summary>
        ///     指示是否生成RETURNING子句。
        /// </summary>
        /// <param name="sourceType">数据源类型。</param>
        /// <returns>需要生成时为true。</returns>
        protected bool IsReturning(EDataSource sourceType)
        {
            return !string.IsNullOrEmpty(_returningColumn) &&
                   (sourceType == EDataSource.PostgreSql || sourceType == EDataSource.Sqlite);
        }

        /// <summary>
        ///     引用字段名。
        /// </summary>
        /// <param name="field">字段名。</param>
        /// <param name="sourceType">数据源类型。</param>
        /// <returns>带引用符的字段名。</returns>
        protected static string QuoteField(string field, EDataSource sourceType)
        {
            return new Field(field).ToString(sourceType);
        }

        /// <summary>
        ///     引用表名。
        /// </summary>
        /// <param name="table">表名。</param>
        /// <param name="sourceType">数据源类型。</param>
        /// <returns>带引用符的表名。</returns>
        protected static string QuoteTable(string table, EDataSource sourceType)
        {
            switch (sourceType)
            {
                case EDataSource.SqlServer:
                    return $"[{table}]";
                case EDataSource.PostgreSql:
                case EDataSource.Oracle:
                    return $"\"{table}\"";
                default:
                    return $"`{table}`";
            }
        }

        /// <summary>
        ///     生成值的字面量形式(仅供日志与审计)。
        /// </summary>
        /// <param name="setter">设值器。</param>
        /// <param name="sourceType">数据源类型。</param>
        /// <returns>值的字面量形式。</returns>
        private static string LiteralValue(IFieldSetter setter, EDataSource sourceType)
        {
            if (setter is NullSetter) return "NULL";
            return setter.ToString(out _, sourceType);
        }
    }
}
