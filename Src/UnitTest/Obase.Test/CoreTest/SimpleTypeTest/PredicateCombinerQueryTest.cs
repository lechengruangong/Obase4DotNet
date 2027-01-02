using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Obase.Core.Common;
using Obase.Providers.Sql;
using Obase.Test.Configuration;
using Obase.Test.CoreTest.FunctionalTest;
using Obase.Test.Domain.SimpleType;

namespace Obase.Test.CoreTest.SimpleTypeTest;

/// <summary>
///     Invoke 解析与 PredicateCombiner 查询下推测试
/// </summary>
[TestFixture]
public class PredicateCombinerQueryTest
{
    /// <summary>
    ///     种子数据起始标识
    /// </summary>
    private const int BaseMarker = 960;

    /// <summary>
    ///     初始化种子数据
    /// </summary>
    [OneTimeSetUp]
    public void SetUp()
    {
        foreach (var dataSource in TestCaseSourceConfigurationManager.DataSources)
        {
            Cleanup(dataSource);
            var context = ContextUtils.CreateContext(dataSource);
            for (var i = 0; i < 3; i++)
                context.CreateSet<JavaBean>().Attach(new JavaBean
                {
                    IntNumber = BaseMarker + i,
                    LongNumber = i + 1,
                    ByteNumber = (byte)(i + 1),
                    CharNumber = 'j',
                    Bool = i % 2 == 0,
                    String = $"pred-{(char)('a' + i)}",
                    Strings = ["pred", ((char)('a' + i)).ToString()],
                    Guid = Guid.NewGuid(),
                    DateTime = DateTime.Now,
                    Date = DateTime.Now,
                    Time = TimeSpan.Zero
                });
            context.SaveChanges();
        }
    }

    /// <summary>
    ///     清理种子数据
    /// </summary>
    [OneTimeTearDown]
    public void Dispose()
    {
        foreach (var dataSource in TestCaseSourceConfigurationManager.DataSources)
            Cleanup(dataSource);
    }

    /// <summary>
    ///     清理种子数据
    /// </summary>
    private static void Cleanup(EDataSource dataSource)
    {
        var context = ContextUtils.CreateContext(dataSource);
        context.CreateSet<JavaBean>().Delete(p => p.IntNumber >= BaseMarker && p.IntNumber < BaseMarker + 10);
    }

    /// <summary>
    ///     使用 Invoke 构造 And 表达式
    /// </summary>
    private static Expression<Func<T, bool>> InvokeAnd<T>(Expression<Func<T, bool>> left,
        Expression<Func<T, bool>> right)
    {
        return Expression.Lambda<Func<T, bool>>(
            Expression.AndAlso(left.Body, Expression.Invoke(right, left.Parameters)), left.Parameters);
    }

    /// <summary>
    ///     使用 Invoke 构造 Or 表达式
    /// </summary>
    private static Expression<Func<T, bool>> InvokeOr<T>(Expression<Func<T, bool>> left,
        Expression<Func<T, bool>> right)
    {
        return Expression.Lambda<Func<T, bool>>(
            Expression.OrElse(left.Body, Expression.Invoke(right, left.Parameters)), left.Parameters);
    }

    /// <summary>
    ///     执行查询并捕获参数化 SQL 视图
    /// </summary>
    private static (List<JavaBean> Rows, SqlParameterizedView View) Query(EDataSource dataSource,
        Expression<Func<JavaBean, bool>> predicate)
    {
        var context = ContextUtils.CreateContext(dataSource);
        var capture = new CaptureSqlViewModule(dataSource);
        context.RegisterModule(capture);
        var rows = context.CreateSet<JavaBean>().Where(predicate).ToList();
        var view = capture.Views.Last(p => p.SqlString.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase));
        return (rows, view);
    }

    /// <summary>
    ///     断言 SQL 已下推 WHERE 条件且带参数
    /// </summary>
    private static void AssertWherePushed(SqlParameterizedView view, string sql)
    {
        Assert.That(sql, Does.Contain("WHERE").IgnoreCase, sql);
        Assert.That(view.Parameters, Is.Not.Empty, sql);
    }

    /// <summary>
    ///     使用 Expression.Invoke 的自定义 And 应能下推 SQL
    /// </summary>
    [TestCaseSource(typeof(TestCaseSourceConfigurationManager),
        nameof(TestCaseSourceConfigurationManager.DataSourceTestCases))]
    public void InvokeAndQueryTest(EDataSource dataSource)
    {
        var min = BaseMarker;
        var max = BaseMarker + 1;
        Expression<Func<JavaBean, bool>> left = p => p.IntNumber >= min;
        Expression<Func<JavaBean, bool>> right = p => p.IntNumber <= max;

        var (rows, view) = Query(dataSource, InvokeAnd(left, right));
        Assert.That(rows.Select(p => p.IntNumber).OrderBy(p => p).ToList(), Is.EqualTo(new[] { BaseMarker, BaseMarker + 1 }));
        AssertWherePushed(view, view.SqlString);
    }

    /// <summary>
    ///     使用 Expression.Invoke 的自定义 Or 应能下推 SQL
    /// </summary>
    [TestCaseSource(typeof(TestCaseSourceConfigurationManager),
        nameof(TestCaseSourceConfigurationManager.DataSourceTestCases))]
    public void InvokeOrQueryTest(EDataSource dataSource)
    {
        var first = BaseMarker;
        var second = BaseMarker + 2;
        Expression<Func<JavaBean, bool>> left = p => p.IntNumber == first;
        Expression<Func<JavaBean, bool>> right = p => p.IntNumber == second;

        var (rows, view) = Query(dataSource, InvokeOr(left, right));
        Assert.That(rows.Select(p => p.IntNumber).OrderBy(p => p).ToList(),
            Is.EqualTo(new[] { BaseMarker, BaseMarker + 2 }));
        AssertWherePushed(view, view.SqlString);
    }

    /// <summary>
    ///     嵌套的 Invoke 表达式应能被递归归一化并下推 SQL
    /// </summary>
    [TestCaseSource(typeof(TestCaseSourceConfigurationManager),
        nameof(TestCaseSourceConfigurationManager.DataSourceTestCases))]
    public void NestedInvokeQueryTest(EDataSource dataSource)
    {
        var min = BaseMarker;
        var lower = BaseMarker + 1;
        var upper = BaseMarker + 2;
        Expression<Func<JavaBean, bool>> first = p => p.IntNumber >= min;
        Expression<Func<JavaBean, bool>> second = p => p.IntNumber >= lower;
        Expression<Func<JavaBean, bool>> third = p => p.IntNumber <= upper;

        var nested = InvokeAnd(InvokeAnd(first, second), third);
        var (rows, view) = Query(dataSource, nested);
        Assert.That(rows.Select(p => p.IntNumber).OrderBy(p => p).ToList(),
            Is.EqualTo(new[] { BaseMarker + 1, BaseMarker + 2 }));
        AssertWherePushed(view, view.SqlString);
    }

    /// <summary>
    ///     非内联目标（委托变量）的 Invoke 不在归一化范围内，应保持原样
    /// </summary>
    [Test]
    public void NonInlineInvokePreservedTest()
    {
        Func<JavaBean, bool> predicate = p => p.IntNumber == BaseMarker;
        var parameter = Expression.Parameter(typeof(JavaBean), "p");
        var expression = Expression.Lambda<Func<JavaBean, bool>>(
            Expression.Invoke(Expression.Constant(predicate), parameter), parameter);

        var normalized = LambdaInvocationNormalizer.Normalize(expression);
        Assert.That(normalized.Body.NodeType, Is.EqualTo(ExpressionType.Invoke));
    }

    /// <summary>
    ///     PredicateCombiner 对闭包变量、字符串、集合、捕获对象属性、bool 与参数名不同的支持
    /// </summary>
    [TestCaseSource(typeof(TestCaseSourceConfigurationManager),
        nameof(TestCaseSourceConfigurationManager.DataSourceTestCases))]
    public void PredicateCombinerWithClosuresTest(EDataSource dataSource)
    {
        var min = BaseMarker;
        var max = BaseMarker + 2;
        var needle = "pred-a";
        var ids = new List<int> { BaseMarker, BaseMarker + 1 };
        var flag = true;
        var targetId = BaseMarker + 2;

        Expression<Func<JavaBean, bool>> expression = p => p.IntNumber >= min;
        expression = expression.And(p => p.IntNumber <= max);
        expression = expression.And(p => p.String.Contains(needle));
        expression = expression.And(p => ids.Contains(p.IntNumber));
        expression = expression.And(p => p.Bool == flag);
        //右侧参数名不同也应正确重绑
        expression = expression.Or(x => x.IntNumber == targetId);

        var (rows, view) = Query(dataSource, expression);
        Assert.That(rows.Select(p => p.IntNumber).OrderBy(p => p).ToList(),
            Is.EqualTo(new[] { BaseMarker, BaseMarker + 2 }));
        AssertWherePushed(view, view.SqlString);

        //捕获对象属性
        var filter = new Filter { Min = BaseMarker, Max = BaseMarker + 2, Keyword = "pred-b", Ids = [BaseMarker + 1] };
        Expression<Func<JavaBean, bool>> captured =
            p => p.IntNumber >= filter.Min && p.IntNumber <= filter.Max &&
                 p.String.Contains(filter.Keyword) && filter.Ids.Contains(p.IntNumber);
        var (objectRows, objectView) = Query(dataSource, captured);
        Assert.That(objectRows.Select(p => p.IntNumber).ToList(), Is.EqualTo(new[] { BaseMarker + 1 }));
        AssertWherePushed(objectView, objectView.SqlString);
    }

    /// <summary>
    ///     PredicateCombiner 的 null 处理保持不变
    /// </summary>
    [Test]
    public void NullHandlingTest()
    {
        Expression<Func<JavaBean, bool>> expression = p => p.IntNumber == BaseMarker;
        Assert.That(expression.And(null), Is.EqualTo(expression));
        Assert.That(((Expression<Func<JavaBean, bool>>)null).Or(expression), Is.EqualTo(expression));
        Assert.Throws<ArgumentNullException>(() => ((Expression<Func<JavaBean, bool>>)null).And(null));
    }

    /// <summary>
    ///     捕获对象属性过滤条件
    /// </summary>
    private class Filter
    {
        public int Min { get; set; }
        public int Max { get; set; }
        public string Keyword { get; set; }
        public List<int> Ids { get; set; }
    }
}
