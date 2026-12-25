using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using MySql.Data.MySqlClient;
using Npgsql;
using Obase.Core;
using Obase.Core.MappingPipeline;
using Obase.Providers.Sql;
using Obase.Providers.Sql.SqlObject;
using Obase.Test.Configuration;
using Obase.Test.Domain.SimpleType;
using Obase.Test.Infrastructure.Configuration;

namespace Obase.Test.CoreTest.FunctionalTest;

/// <summary>
///     QuerySqlParameteredView查看执行的SQL语句测试
/// </summary>
[TestFixture]
public class SqlParameteredViewTest
{
    /// <summary>
    ///     构造实例 为上下文赋值
    /// </summary>
    [OneTimeSetUp]
    public void SetUp()
    {
        foreach (var dataSource in TestCaseSourceConfigurationManager.DataSources)
        {
            var context = ContextUtils.CreateContext(dataSource);
            //清理可能的冗余数据
            context.CreateSet<JavaBean>().Delete(p => p.IntNumber > 0);

            //添加新对象
            for (var i = 1; i < 21; i++)
                context.CreateSet<JavaBean>().Attach(new JavaBean
                {
                    Bool = i % 2 == 0,
                    DateTime = DateTime.Now,
                    DecimalNumber = new decimal(Math.Pow(Math.PI, i)),
                    IntNumber = i,
                    LongNumber = i,
                    ByteNumber = (byte)i,
                    Guid = Guid.NewGuid(),
                    CharNumber = '\u006A',
                    FloatNumber = (float)Math.Pow(Math.PI, i),
                    DoubleNumber = (float)Math.Pow(Math.PI, i),
                    Time = new TimeSpan(0, 8, 40, 0),
                    Date = DateTime.Now,
                    String = $"{i}号字符串",
                    Strings = [$"{i - 1}", $"{i}", $"{i + 1}"]
                });

            context.SaveChanges();
        }
    }

    /// <summary>
    ///     销毁对象
    /// </summary>
    [OneTimeTearDown]
    public void Dispose()
    {
        foreach (var dataSource in TestCaseSourceConfigurationManager.DataSources)
        {
            var context = ContextUtils.CreateContext(dataSource);
            //清理可能的冗余数据
            context.CreateSet<JavaBean>().Delete(p => p.IntNumber > 0);
        }
    }

    /// <summary>
    ///     测试查看执行的SQL语句
    /// </summary>
    [TestCaseSource(typeof(TestCaseSourceConfigurationManager),
        nameof(TestCaseSourceConfigurationManager.DataSourceTestCases))]
    public void ViewTest(EDataSource dataSource)
    {
        var context = ContextUtils.CreateContext(dataSource);
        //模块仅对当前上下文有效 如果需要都生效 把注册代码放置于构造函数中
        context.RegisterModule(new QueryTestModule(dataSource));

        //测试较为复杂条件
        var whereResult = context.CreateSet<JavaBean>()
            .Where(p => p.IntNumber > 0 && p.DecimalNumber > 987 && p.Strings.Contains("2") == false).ToList();

        Assert.That(whereResult.Count, Is.EqualTo(9));
        //测试几种布尔值的查询
        whereResult = [.. context.CreateSet<JavaBean>().Where(p => true)];

        Assert.That(whereResult.Count, Is.EqualTo(20));

        //测试常数表达式置于比较前方
        whereResult =
        [
            .. context.CreateSet<JavaBean>()
                .Where(p => 0 < p.IntNumber && 987 < p.DecimalNumber && p.Strings.Contains("2") == false)
        ];

        Assert.That(whereResult.Count, Is.EqualTo(9));

        //测试几种取空
        whereResult = [.. context.CreateSet<JavaBean>().Where(p => null != p.String)];

        Assert.That(whereResult.Count, Is.EqualTo(20));

        whereResult = [.. context.CreateSet<JavaBean>().Where(p => "" != p.String)];

        Assert.That(whereResult.Count, Is.EqualTo(20));
    }

    /// <summary>
    ///     测试SimpleViewString按数据源将参数替换为可以直接执行的SQL字面量
    /// </summary>
    [TestCaseSource(typeof(TestCaseSourceConfigurationManager),
        nameof(TestCaseSourceConfigurationManager.DataSourceTestCases))]
    public void SimpleViewStringTest(EDataSource dataSource)
    {
        const int marker = 101;
        const string specialText = "测试\\ 路径? @constantValue\n第二行";
        var context = ContextUtils.CreateContext(dataSource);
        var capture = new CaptureSqlViewModule(dataSource);
        context.RegisterModule(capture);
        try
        {
            context.CreateSet<JavaBean>().Delete(p => p.IntNumber == marker);
            capture.Views.Clear();
            context.CreateSet<JavaBean>().Attach(new JavaBean
            {
                Bool = true,
                DateTime = new DateTime(2024, 12, 31, 23, 59, 58, 765),
                DecimalNumber = 123.45m,
                IntNumber = marker,
                LongNumber = marker,
                ByteNumber = 9,
                CharNumber = '\u006A',
                FloatNumber = 1.25f,
                DoubleNumber = 2.5d,
                Guid = Guid.NewGuid(),
                Time = new TimeSpan(0, 8, 40, 0),
                Date = new DateTime(2024, 12, 31),
                String = specialText,
                Strings = ["a'b", "c\\d", "e?f"]
            });
            context.SaveChanges();

            //保存管道产生的参数化视图：布尔值应按数据源变成1/0或TRUE/FALSE
            var insertView = capture.Views.FirstOrDefault(p =>
                p.SqlString.TrimStart().StartsWith("INSERT", StringComparison.OrdinalIgnoreCase));
            Assert.That(insertView, Is.Not.Null);
            Assert.That(insertView.SimpleViewString, Does.Not.Contain("True").And.Not.Contain("False"));
            if (dataSource == EDataSource.PostgreSql)
                Assert.That(insertView.SimpleViewString, Does.Contain(",TRUE,"));
            else
                Assert.That(insertView.SimpleViewString, Does.Contain(",1,"));

            capture.Views.Clear();
            var rows = context.CreateSet<JavaBean>()
                .Where(p => p.IntNumber == marker && p.String == specialText && p.Bool == true &&
                            p.DecimalNumber > 0 && p.DateTime > new DateTime(2000, 1, 1))
                .ToList();
            Assert.That(rows.Count, Is.EqualTo(1));

            var queryView = capture.Views.LastOrDefault(p =>
                p.SqlString.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase) &&
                p.Parameters.Count > 0);
            Assert.That(queryView, Is.Not.Null);
            var simpleSql = queryView.SimpleViewString;
            //原有的参数占位符均应被替换
            foreach (var key in queryView.Parameters.Keys)
                Assert.That(simpleSql, Does.Not.Contain(key));
            if (dataSource == EDataSource.SqlServer)
                Assert.That(simpleSql, Does.Contain("N'"));
            else if (dataSource == EDataSource.MySql)
            {
                Assert.That(simpleSql, Does.Contain("\\\\"));
                Assert.That(simpleSql, Does.Contain("\\n"));
            }

            //生成的SQL可以直接在对应数据源上执行并得到与参数化查询一致的结果
            using (var connection = CreateConnection(dataSource))
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = simpleSql;
                    using (var reader = command.ExecuteReader())
                    {
                        var count = 0;
                        while (reader.Read()) count++;
                        Assert.That(count, Is.EqualTo(1));
                    }
                }
            }

            //字符串中的单引号应按数据源正确转义（双写），生成的SQL同样可以直接执行
            capture.Views.Clear();
            const string quotedText = "O'Brien";
            var quotedRows = context.CreateSet<JavaBean>().Where(p => p.String == quotedText).ToList();
            Assert.That(quotedRows.Count, Is.EqualTo(0));
            var quotedView = capture.Views.LastOrDefault(p =>
                p.SqlString.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase) &&
                p.Parameters.Count > 0);
            Assert.That(quotedView, Is.Not.Null);
            var quotedSql = quotedView.SimpleViewString;
            Assert.That(quotedSql, Does.Contain("O''Brien"));
            Assert.That(quotedSql, Does.Not.Contain("O'Brien"));
            using (var connection = CreateConnection(dataSource))
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = quotedSql;
                    using (var reader = command.ExecuteReader())
                    {
                        var count = 0;
                        while (reader.Read()) count++;
                        Assert.That(count, Is.EqualTo(0));
                    }
                }
            }
        }
        finally
        {
            context.CreateSet<JavaBean>().Delete(p => p.IntNumber == marker);
        }
    }

    /// <summary>
    ///     创建测试数据源对应的数据库连接
    /// </summary>
    private static DbConnection CreateConnection(EDataSource dataSource)
    {
        switch (dataSource)
        {
            case EDataSource.SqlServer:
                return new SqlConnection(RelationshipDataBaseConfigurationManager.SqlServerConnectionString);
            case EDataSource.MySql:
                return new MySqlConnection(RelationshipDataBaseConfigurationManager.MySqlConnectionString);
            case EDataSource.Sqlite:
                return new SqliteConnection(RelationshipDataBaseConfigurationManager.SqliteConnectionString);
            case EDataSource.PostgreSql:
                return new NpgsqlConnection(RelationshipDataBaseConfigurationManager.PostgreSqlConnectionString);
            default:
                throw new ArgumentOutOfRangeException(nameof(dataSource), dataSource,
                    $"暂无{dataSource}对应的数据库连接.");
        }
    }
}

/// <summary>
///     用于显示Sql语句的模块
/// </summary>
public class QueryTestModule : IMappingModule
{
    /// <summary>
    ///     当前的数据源
    /// </summary>
    private readonly EDataSource _dataSource;

    /// <summary>
    ///     构造用于显示Sql语句的模块
    /// </summary>
    public QueryTestModule(EDataSource dataSource)
    {
        _dataSource = dataSource;
    }

    /// <summary>
    ///     初始化映射模块。
    /// </summary>
    /// <param name="savingPipeline">"保存"管道。</param>
    /// <param name="deletingPipeline">"删除"管道。</param>
    /// <param name="queryPipeline">"查询"管道。</param>
    /// <param name="directlyChangingPipeline">"就地修改"管道。</param>
    /// <param name="objectContext">对象上下文</param>
    public void Init(ISavingPipeline savingPipeline, IDeletingPipeline deletingPipeline,
        IQueryPipeline queryPipeline,
        IDirectlyChangingPipeline directlyChangingPipeline, ObjectContext objectContext)
    {
        savingPipeline.PreExecuteCommand += (sender, args) =>
        {
            Assert.That(sender, Is.Not.Null);
            //用QuerySqlParameteredView进行处理
            var view = SqlParameterizedView.GetSqlParameterizedView((ChangeSql)args.Command,
                _dataSource);
            Assert.That(view, Is.Not.Null);
            Assert.That(view.SqlString, Is.Not.Null);
            Assert.That(view.Parameters, Is.Not.Null);
            Assert.That(view.SimpleViewString, Is.Not.Null);
        };

        savingPipeline.PostExecuteCommand += (sender, args) =>
        {
            Assert.That(sender, Is.Not.Null);
            //用QuerySqlParameteredView进行处理
            var view = SqlParameterizedView.GetSqlParameterizedView((ChangeSql)args.Command,
                _dataSource);
            Assert.That(view, Is.Not.Null);
            Assert.That(view.SqlString, Is.Not.Null);
            Assert.That(view.Parameters, Is.Not.Null);
            Assert.That(view.SimpleViewString, Is.Not.Null);
        };

        queryPipeline.PreExecuteCommand += (sender, args) =>
        {
            Assert.That(sender, Is.Not.Null);
            //用QuerySqlParameteredView进行处理
            var view = SqlParameterizedView.GetSqlParameterizedView((QuerySql)args.Context.Command,
                _dataSource);
            Assert.That(view, Is.Not.Null);
            Assert.That(view.SqlString, Is.Not.Null);
            Assert.That(view.Parameters, Is.Not.Null);
            Assert.That(view.SimpleViewString, Is.Not.Null);
        };

        queryPipeline.PostExecuteCommand += (sender, args) =>
        {
            Assert.That(sender, Is.Not.Null);
            //用QuerySqlParameteredView进行处理
            var view = SqlParameterizedView.GetSqlParameterizedView((QuerySql)args.Context.Command,
                _dataSource);
            Assert.That(view, Is.Not.Null);
            Assert.That(view.SqlString, Is.Not.Null);
            Assert.That(view.Parameters, Is.Not.Null);
            Assert.That(view.SimpleViewString, Is.Not.Null);
        };
    }
}

/// <summary>
///     捕获SQL参数化视图的映射模块
/// </summary>
public class CaptureSqlViewModule : IMappingModule
{
    /// <summary>
    ///     当前的数据源
    /// </summary>
    private readonly EDataSource _dataSource;

    /// <summary>
    ///     构造捕获SQL参数化视图的模块
    /// </summary>
    public CaptureSqlViewModule(EDataSource dataSource)
    {
        _dataSource = dataSource;
    }

    /// <summary>
    ///     捕获到的参数化视图
    /// </summary>
    public List<SqlParameterizedView> Views { get; } = [];

    /// <summary>
    ///     初始化映射模块
    /// </summary>
    public void Init(ISavingPipeline savingPipeline, IDeletingPipeline deletingPipeline,
        IQueryPipeline queryPipeline,
        IDirectlyChangingPipeline directlyChangingPipeline, ObjectContext objectContext)
    {
        savingPipeline.PreExecuteCommand += (sender, args) =>
        {
            if (args.Command is ChangeSql changeSql)
                Views.Add(SqlParameterizedView.GetSqlParameterizedView(changeSql, _dataSource));
        };
        queryPipeline.PreExecuteCommand += (sender, args) =>
        {
            if (args.Context.Command is QuerySql querySql)
                Views.Add(SqlParameterizedView.GetSqlParameterizedView(querySql, _dataSource));
        };
    }
}
