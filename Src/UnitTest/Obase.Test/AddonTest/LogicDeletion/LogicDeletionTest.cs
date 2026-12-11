using System;
using System.Linq;
using Obase.LogicDeletion;
using Obase.Providers.Sql;
using Obase.Test.Configuration;

namespace Obase.Test.AddonTest.LogicDeletion;

/// <summary>
///     代码配置的逻辑删除(有定义的字段)测试
/// </summary>
[TestFixture]
public class LogicDeletionTest
{
    /// <summary>
    ///     构造实例 为上下文赋值
    /// </summary>
    [OneTimeSetUp]
    public void SetUp()
    {
        foreach (var dataSource in TestCaseSourceConfigurationManager.DataSources)
        {
            var context = ContextUtils.CreateAddonContext(dataSource);

            //销毁可能的冗余数据
            context.CreateSet<Obase.AddonTest.Domain.LogicDeletion.LogicDeletion>().Delete(p => p.IntNumber > 0);

            //添加新对象 一半删除一半没删除
            for (var i = 1; i < 21; i++)
                context.Attach(new Obase.AddonTest.Domain.LogicDeletion.LogicDeletion
                {
                    Bool = i % 2 == 0,
                    DateTime = DateTime.Now,
                    DecimalNumber = Math.Pow(Math.PI, i),
                    IntNumber = i,
                    String = $"{i}号字符串"
                });

            context.SaveChanges();
        }
    }

    /// <summary>
    ///     销毁
    /// </summary>
    [OneTimeTearDown]
    public void Dispose()
    {
        foreach (var dataSource in TestCaseSourceConfigurationManager.DataSources)
        {
            var context = ContextUtils.CreateAddonContext(dataSource);

            //销毁可能的冗余数据
            context.CreateSet<Obase.AddonTest.Domain.LogicDeletion.LogicDeletion>().Delete(p => p.IntNumber > 0);
        }
    }

    /// <summary>
    ///     简单的增删改查测试
    /// </summary>
    [TestCaseSource(typeof(TestCaseSourceConfigurationManager),
        nameof(TestCaseSourceConfigurationManager.DataSourceTestCases))]
    public void QueryTest(EDataSource dataSource)
    {
        var context = ContextUtils.CreateAddonContext(dataSource);

        //新对象直接删除
        var newObject = new Obase.AddonTest.Domain.LogicDeletion.LogicDeletion
        {
            DateTime = DateTime.Now,
            DecimalNumber = Math.Pow(Math.PI, 0),
            IntNumber = 0,
            String = "0号字符串"
        };
        context.CreateSet<Obase.AddonTest.Domain.LogicDeletion.LogicDeletion>().RemoveLogically(newObject);

        context = ContextUtils.CreateAddonContext(dataSource);
        //无条件查询
        var list = context.CreateSet<Obase.AddonTest.Domain.LogicDeletion.LogicDeletion>().ToList();

        //有10个
        Assert.That(list.Count, Is.EqualTo(10));

        //逻辑删除其中部分
        foreach (var logicDeletion in list)
            //逻辑删除所有带1的字符串值 包含1,10,11,13,15,17,19
            if (logicDeletion.String.Contains("1"))
                context.CreateSet<Obase.AddonTest.Domain.LogicDeletion.LogicDeletion>().RemoveLogically(logicDeletion);
        context.SaveChanges();

        //查询
        list = context.CreateSet<Obase.AddonTest.Domain.LogicDeletion.LogicDeletion>().ToList();

        //有4个
        Assert.That(list.Count, Is.EqualTo(4));

        //测试直接逻辑删除
        context.CreateSet<Obase.AddonTest.Domain.LogicDeletion.LogicDeletion>().DeleteLogically(p => p.IntNumber <= 5);

        //查询
        list = context.CreateSet<Obase.AddonTest.Domain.LogicDeletion.LogicDeletion>().ToList();

        //有2个
        Assert.That(list.Count, Is.EqualTo(2));

        //测试恢复
        context.CreateSet<Obase.AddonTest.Domain.LogicDeletion.LogicDeletion>()
            .RecoveryLogically(p => p.IntNumber >= 0);

        //查询
        list = context.CreateSet<Obase.AddonTest.Domain.LogicDeletion.LogicDeletion>().ToList();

        //有20个
        Assert.That(list.Count, Is.EqualTo(20));
    }

    /// <summary>
    ///     批量插入的对象同样参与逻辑删除的查询过滤与逻辑删除/恢复
    /// </summary>
    [TestCaseSource(typeof(TestCaseSourceConfigurationManager),
        nameof(TestCaseSourceConfigurationManager.DataSourceTestCases))]
    public void BatchInsertWithLogicDeletionTest(EDataSource dataSource)
    {
        var batchNo = Guid.NewGuid().ToString("N");
        try
        {
            var context = ContextUtils.CreateAddonContext(dataSource);

            //批量插入10个未逻辑删除的对象
            var objects = new System.Collections.Generic.List<Obase.AddonTest.Domain.LogicDeletion.LogicDeletion>();
            for (var i = 0; i < 10; i++)
                objects.Add(new Obase.AddonTest.Domain.LogicDeletion.LogicDeletion
                {
                    Bool = false,
                    DateTime = DateTime.Now,
                    DecimalNumber = i,
                    IntNumber = 1001 + i,
                    String = batchNo
                });
            context.CreateSet<Obase.AddonTest.Domain.LogicDeletion.LogicDeletion>().InsertRange(objects);
            context.SaveChanges();

            //查询时自动附加逻辑删除字段的过滤条件 能查到这10个
            Assert.That(
                context.CreateSet<Obase.AddonTest.Domain.LogicDeletion.LogicDeletion>()
                    .Count(p => p.String == batchNo), Is.EqualTo(10));

            //逻辑删除前5个
            context.CreateSet<Obase.AddonTest.Domain.LogicDeletion.LogicDeletion>()
                .DeleteLogically(p => p.String == batchNo && p.IntNumber <= 1005);
            Assert.That(
                context.CreateSet<Obase.AddonTest.Domain.LogicDeletion.LogicDeletion>()
                    .Count(p => p.String == batchNo), Is.EqualTo(5));

            //恢复
            context.CreateSet<Obase.AddonTest.Domain.LogicDeletion.LogicDeletion>()
                .RecoveryLogically(p => p.String == batchNo);
            Assert.That(
                context.CreateSet<Obase.AddonTest.Domain.LogicDeletion.LogicDeletion>()
                    .Count(p => p.String == batchNo), Is.EqualTo(10));
        }
        finally
        {
            //物理删除本用例的数据 避免影响同夹具的其他用例
            var cleanup = ContextUtils.CreateAddonContext(dataSource);
            cleanup.CreateSet<Obase.AddonTest.Domain.LogicDeletion.LogicDeletion>()
                .Delete(p => p.String == batchNo);
        }
    }
}