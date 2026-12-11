/*
┌──────────────────────────────────────────────────────────────┐
│　描   述：无关联对象的批量插入与性能对比测试.
│　作   者：Obase开发团队
│　版权所有：武汉乐程软工科技有限公司
│　创建时间：2026-12-11 09:00:00
└──────────────────────────────────────────────────────────────┘
*/

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using Obase.Providers.Sql;
using Obase.Test.Configuration;
using Obase.Test.Domain.SimpleType;

namespace Obase.Test.CoreTest.SimpleTypeTest;

/// <summary>
///     无关联对象的批量插入测试:批量与普通插入的数据正确性、性能对比
/// </summary>
[TestFixture]
public class BatchInsertSimpleTypeTest
{
    /// <summary>
    ///     测试行数
    /// </summary>
    private const int RowCount = 1000;

    /// <summary>
    ///     标识下界 与其他用例区分
    /// </summary>
    private const int KeyBase = 900000;

    /// <summary>
    ///     清理冗余数据
    /// </summary>
    [OneTimeSetUp]
    public void SetUp()
    {
        Cleanup();
    }

    /// <summary>
    ///     清理数据
    /// </summary>
    [OneTimeTearDown]
    public void Dispose()
    {
        Cleanup();
    }

    /// <summary>
    ///     清理测试数据
    /// </summary>
    private static void Cleanup()
    {
        foreach (var dataSource in TestCaseSourceConfigurationManager.DataSources)
        {
            var context = ContextUtils.CreateContext(dataSource);
            context.CreateSet<JavaBean>().Delete(p => p.IntNumber >= KeyBase && p.IntNumber < KeyBase + RowCount * 2);
        }
    }

    /// <summary>
    ///     批量插入与普通插入的数据正确性,并比较耗时
    /// </summary>
    [TestCaseSource(typeof(TestCaseSourceConfigurationManager),
        nameof(TestCaseSourceConfigurationManager.DataSourceTestCases))]
    public void InsertRange_SingleType_ComparesPerformance(EDataSource dataSource)
    {
        //清空本次范围的数据
        var cleanupContext = ContextUtils.CreateContext(dataSource);
        cleanupContext.CreateSet<JavaBean>().Delete(p => p.IntNumber >= KeyBase && p.IntNumber < KeyBase + RowCount * 2);

        //普通插入:逐个Attach后一次SaveChanges
        var normalBeans = BuildBeans(RowCount);
        var normalContext = ContextUtils.CreateContext(dataSource);
        var normalWatch = Stopwatch.StartNew();
        foreach (var bean in normalBeans) normalContext.Attach(bean);
        normalContext.SaveChanges();
        normalWatch.Stop();

        Assert.That(normalContext.CreateSet<JavaBean>().Count(p => p.IntNumber >= KeyBase && p.IntNumber < KeyBase + RowCount),
            Is.EqualTo(RowCount));

        //清空普通插入的数据
        var betweenContext = ContextUtils.CreateContext(dataSource);
        betweenContext.CreateSet<JavaBean>().Delete(p => p.IntNumber >= KeyBase && p.IntNumber < KeyBase + RowCount * 2);

        //批量插入:登记后一次SaveChanges
        var batchBeans = BuildBeans(RowCount);
        var batchContext = ContextUtils.CreateContext(dataSource);
        var batchWatch = Stopwatch.StartNew();
        batchContext.CreateSet<JavaBean>().InsertRange(batchBeans);
        batchContext.SaveChanges();
        batchWatch.Stop();

        Assert.That(batchContext.CreateSet<JavaBean>().Count(p => p.IntNumber >= KeyBase && p.IntNumber < KeyBase + RowCount),
            Is.EqualTo(RowCount));

        var normalElapsed = normalWatch.Elapsed.TotalMilliseconds;
        var batchElapsed = batchWatch.Elapsed.TotalMilliseconds;
        TestContext.Out.WriteLine(
            $"{dataSource}: 普通插入{RowCount}行 {normalElapsed:F0}ms, 批量插入 {batchElapsed:F0}ms, 提速 {normalElapsed / batchElapsed:F2}x");

        //批量插入不得慢于普通插入(Sqlite的批量收益最小,留出波动余量)
        if (dataSource == EDataSource.Sqlite)
            Assert.That(batchElapsed, Is.LessThan(normalElapsed * 1.5),
                $"批量插入耗时{batchElapsed:F0}ms,普通插入{normalElapsed:F0}ms");
        else
            Assert.That(batchElapsed, Is.LessThan(normalElapsed),
                $"批量插入耗时{batchElapsed:F0}ms,普通插入{normalElapsed:F0}ms");
    }

    /// <summary>
    ///     构造测试对象
    /// </summary>
    /// <param name="count">数量。</param>
    /// <returns>测试对象集合。</returns>
    private static List<JavaBean> BuildBeans(int count)
    {
        var beans = new List<JavaBean>(count);
        for (var i = 0; i < count; i++)
            beans.Add(new JavaBean
            {
                IntNumber = KeyBase + i,
                LongNumber = i,
                ByteNumber = (byte)(i % 100),
                CharNumber = 'A',
                FloatNumber = i,
                DoubleNumber = i,
                DecimalNumber = i,
                DateTime = new DateTime(2026, 1, 1),
                Time = TimeSpan.FromSeconds(i),
                Date = new DateTime(2026, 1, 1),
                String = $"批量插入-{i}",
                Bool = i % 2 == 0,
                Guid = Guid.NewGuid(),
                Strings = new[] { "a", "b" },
                Numbers = new List<long> { i },
                NullableNumbers = new List<long?> { i }
            });
        return beans;
    }
}
