/*
┌──────────────────────────────────────────────────────────────┐
│　描   述：批量插入的基础行为测试.
│　作   者：Obase开发团队
│　版权所有：武汉乐程软工科技有限公司
│　创建时间：2026-12-11 09:00:00
└──────────────────────────────────────────────────────────────┘
*/

using System;
using System.Collections.Generic;
using System.Linq;
using Obase.Core.Saving;
using Obase.Providers.Sql;
using Obase.Test.Configuration;
using Obase.Test.Domain.Association;
using Obase.Test.Domain.Functional;

namespace Obase.Test.CoreTest.FunctionalTest;

/// <summary>
///     批量插入的基础行为测试:登记时机、不跟踪、标识取回与回填、防重复插入、事务与复杂属性
/// </summary>
[TestFixture]
public class BatchInsertTest
{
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
    ///     清理批量插入写入的数据
    /// </summary>
    private static void Cleanup()
    {
        foreach (var dataSource in TestCaseSourceConfigurationManager.DataSources)
        {
            var context = ContextUtils.CreateContext(dataSource);
            context.CreateSet<Question>().Delete(p => p.ImportBatchNo != null);
            context.CreateSet<QuestionOption>().Delete(p => p.Id > 0);
            context.CreateSet<ContactPerson>().Delete(p => p.Id > 0);
        }
    }

    /// <summary>
    ///     登记后、SaveChanges前不写库;SaveChanges后写入且再次保存不会重复插入(不跟踪)
    /// </summary>
    [TestCaseSource(typeof(TestCaseSourceConfigurationManager),
        nameof(TestCaseSourceConfigurationManager.DataSourceTestCases))]
    public void InsertRangeNotExecutedUntilSaveChangesTest(EDataSource dataSource)
    {
        var context = ContextUtils.CreateContext(dataSource);
        var batchNo = Guid.NewGuid().ToString("N");
        var questions = BuildQuestions(3, batchNo);

        context.CreateSet<Question>().InsertRange(questions);

        //登记后 尚未写库
        Assert.That(context.CreateSet<Question>().Count(p => p.ImportBatchNo == batchNo), Is.EqualTo(0));

        context.SaveChanges();

        //写入3行
        Assert.That(context.CreateSet<Question>().Count(p => p.ImportBatchNo == batchNo), Is.EqualTo(3));

        //不进入对象仓 再次保存不会重复插入
        context.SaveChanges();
        Assert.That(context.CreateSet<Question>().Count(p => p.ImportBatchNo == batchNo), Is.EqualTo(3));
    }

    /// <summary>
    ///     默认None:不取回也不回填自增标识
    /// </summary>
    [TestCaseSource(typeof(TestCaseSourceConfigurationManager),
        nameof(TestCaseSourceConfigurationManager.DataSourceTestCases))]
    public void InsertRangeDefaultOptionsDoesNotBackfillIdentityTest(EDataSource dataSource)
    {
        var context = ContextUtils.CreateContext(dataSource);
        var batchNo = Guid.NewGuid().ToString("N");
        var questions = BuildQuestions(3, batchNo);

        context.CreateSet<Question>().InsertRange(questions);
        context.SaveChanges();

        //默认不回填
        Assert.That(questions.All(p => p.Id == 0), Is.True);
        Assert.That(context.CreateSet<Question>().Count(p => p.ImportBatchNo == batchNo), Is.EqualTo(3));
    }

    /// <summary>
    ///     Auto:取回并回填自增标识 且回填值与库中实际值一致
    /// </summary>
    [TestCaseSource(typeof(TestCaseSourceConfigurationManager),
        nameof(TestCaseSourceConfigurationManager.DataSourceTestCases))]
    public void InsertRangeIdentityAutoBackfillsIdentityTest(EDataSource dataSource)
    {
        var context = ContextUtils.CreateContext(dataSource);
        var batchNo = Guid.NewGuid().ToString("N");
        var questions = BuildQuestions(10, batchNo);

        var options = new BatchInsertOptions { IdentityRetrieval = EIdentityRetrieval.Auto };
        context.CreateSet<Question>().InsertRange(questions, options);
        context.SaveChanges();

        //已回填 且互不相同
        Assert.That(questions.All(p => p.Id > 0), Is.True);
        Assert.That(questions.Select(p => p.Id).Distinct().Count(), Is.EqualTo(questions.Count));

        //与库中实际值逐行相等
        var saved = context.CreateSet<Question>()
            .Where(p => p.ImportBatchNo == batchNo)
            .OrderBy(p => p.Id)
            .ToList()
            .Select(p => p.Id)
            .ToList();
        Assert.That(saved, Is.EqualTo(questions.Select(p => p.Id).OrderBy(p => p).ToList()));
    }

    /// <summary>
    ///     PerRow:逐行取回并回填(SqlServer走降级 同样回填)
    /// </summary>
    [TestCaseSource(typeof(TestCaseSourceConfigurationManager),
        nameof(TestCaseSourceConfigurationManager.DataSourceTestCases))]
    public void InsertRangeIdentityPerRowBackfillsIdentityTest(EDataSource dataSource)
    {
        var context = ContextUtils.CreateContext(dataSource);
        var batchNo = Guid.NewGuid().ToString("N");
        var questions = BuildQuestions(5, batchNo);

        var options = new BatchInsertOptions { IdentityRetrieval = EIdentityRetrieval.PerRow };
        context.CreateSet<Question>().InsertRange(questions, options);
        context.SaveChanges();

        Assert.That(questions.All(p => p.Id > 0), Is.True);
        Assert.That(questions.Select(p => p.Id).Distinct().Count(), Is.EqualTo(questions.Count));
    }

    /// <summary>
    ///     先Attach再批量登记 同一次SaveChanges只写入一行
    /// </summary>
    [TestCaseSource(typeof(TestCaseSourceConfigurationManager),
        nameof(TestCaseSourceConfigurationManager.DataSourceTestCases))]
    public void InsertRangeAttachFirstWritesOnceTest(EDataSource dataSource)
    {
        var context = ContextUtils.CreateContext(dataSource);
        var batchNo = Guid.NewGuid().ToString("N");
        var question = BuildQuestions(1, batchNo)[0];

        context.Attach(question);
        context.CreateSet<Question>().InsertRange([question]);
        context.SaveChanges();

        Assert.That(context.CreateSet<Question>().Count(p => p.ImportBatchNo == batchNo), Is.EqualTo(1));
    }

    /// <summary>
    ///     同一实例重复登记 只写入一行
    /// </summary>
    [TestCaseSource(typeof(TestCaseSourceConfigurationManager),
        nameof(TestCaseSourceConfigurationManager.DataSourceTestCases))]
    public void InsertRangeSameInstanceTwiceWritesOnceTest(EDataSource dataSource)
    {
        var context = ContextUtils.CreateContext(dataSource);
        var batchNo = Guid.NewGuid().ToString("N");
        var question = BuildQuestions(1, batchNo)[0];

        context.CreateSet<Question>().InsertRange([question]);
        context.CreateSet<Question>().InsertRange([question]);
        context.SaveChanges();

        Assert.That(context.CreateSet<Question>().Count(p => p.ImportBatchNo == batchNo), Is.EqualTo(1));
    }

    /// <summary>
    ///     批量写入后再Attach同一实例 抛InvalidOperationException
    /// </summary>
    [TestCaseSource(typeof(TestCaseSourceConfigurationManager),
        nameof(TestCaseSourceConfigurationManager.DataSourceTestCases))]
    public void InsertRangeThenAttachThrowsTest(EDataSource dataSource)
    {
        var context = ContextUtils.CreateContext(dataSource);
        var batchNo = Guid.NewGuid().ToString("N");
        var question = BuildQuestions(1, batchNo)[0];

        context.CreateSet<Question>().InsertRange([question]);
        context.SaveChanges();

        Assert.Throws<InvalidOperationException>(() => context.Attach(question));
    }

    /// <summary>
    ///     Auto回填后 用另一个实例承载同一标识Attach 也抛出
    /// </summary>
    [TestCaseSource(typeof(TestCaseSourceConfigurationManager),
        nameof(TestCaseSourceConfigurationManager.DataSourceTestCases))]
    public void InsertRangeOtherInstanceSameKeyThrowsTest(EDataSource dataSource)
    {
        var context = ContextUtils.CreateContext(dataSource);
        var batchNo = Guid.NewGuid().ToString("N");
        var question = BuildQuestions(1, batchNo)[0];

        var options = new BatchInsertOptions { IdentityRetrieval = EIdentityRetrieval.Auto };
        context.CreateSet<Question>().InsertRange([question], options);
        context.SaveChanges();

        var sameKey = new Question { Id = question.Id, QuestionNo = "OTHER", Title = "另一个实例" };
        Assert.Throws<InvalidOperationException>(() => context.Attach(sameKey));
    }

    /// <summary>
    ///     外层事务回滚后不落库;ClearPendingBatchInserts后不再执行
    /// </summary>
    [TestCaseSource(typeof(TestCaseSourceConfigurationManager),
        nameof(TestCaseSourceConfigurationManager.DataSourceTestCases))]
    public void InsertRangeRollbackDoesNotPersistAndClearStopsExecutionTest(EDataSource dataSource)
    {
        var context = ContextUtils.CreateContext(dataSource);
        var batchNo = Guid.NewGuid().ToString("N");

        context.BeginTransaction();
        context.CreateSet<Question>().InsertRange(BuildQuestions(2, batchNo));
        context.SaveChanges();
        context.RollbackTransaction();

        //回滚后不落库
        Assert.That(context.CreateSet<Question>().Count(p => p.ImportBatchNo == batchNo), Is.EqualTo(0));

        //清空后再次保存不执行
        context.CreateSet<Question>().InsertRange(BuildQuestions(2, batchNo));
        context.ClearPendingBatchInserts();
        context.SaveChanges();
        Assert.That(context.CreateSet<Question>().Count(p => p.ImportBatchNo == batchNo), Is.EqualTo(0));
    }

    /// <summary>
    ///     批量插入复杂属性为空的实体 与单条路径一致地写入空值
    /// </summary>
    [TestCaseSource(typeof(TestCaseSourceConfigurationManager),
        nameof(TestCaseSourceConfigurationManager.DataSourceTestCases))]
    public void InsertRangeComplexAttributeNullWritesNullTest(EDataSource dataSource)
    {
        var context = ContextUtils.CreateContext(dataSource);

        var persons = new List<ContactPerson>
        {
            new() { Name = "批量空复杂属性", Contact = null },
            new()
            {
                Name = "批量含复杂属性",
                Contact = new ContactDetail { Street = "批量街", City = "批量市", Postcode = "100000" }
            }
        };
        context.CreateSet<ContactPerson>().InsertRange(persons);
        context.SaveChanges();

        var saved = context.CreateSet<ContactPerson>()
            .Where(p => p.Name.StartsWith("批量"))
            .OrderBy(p => p.Name)
            .ToList();
        Assert.That(saved.Count, Is.EqualTo(2));
        var nullPerson = saved.First(p => p.Name == "批量空复杂属性");
        Assert.That(nullPerson.Contact == null || (nullPerson.Contact.Street == null &&
                                                  nullPerson.Contact.City == null &&
                                                  nullPerson.Contact.Postcode == null), Is.True);
        var valuePerson = saved.First(p => p.Name == "批量含复杂属性");
        Assert.That(valuePerson.Contact, Is.Not.Null);
        Assert.That(valuePerson.Contact.Street, Is.EqualTo("批量街"));
    }

    /// <summary>
    ///     自定义每语句行数上限时 按上限分块并正确插入
    /// </summary>
    [TestCaseSource(typeof(TestCaseSourceConfigurationManager),
        nameof(TestCaseSourceConfigurationManager.DataSourceTestCases))]
    public void InsertRangeMaxRowsPerStatementTest(EDataSource dataSource)
    {
        var context = ContextUtils.CreateContext(dataSource);
        var batchNo = Guid.NewGuid().ToString("N");
        var questions = BuildQuestions(10, batchNo);

        //每语句只允许2行 分块规则应接受该上限
        var options = new BatchInsertOptions { MaxRowsPerStatement = 2 };
        context.CreateSet<Question>().InsertRange(questions, options);
        context.SaveChanges();

        Assert.That(context.CreateSet<Question>().Count(p => p.ImportBatchNo == batchNo), Is.EqualTo(10));
    }

    /// <summary>
    ///     构造测试数据
    /// </summary>
    private static List<Question> BuildQuestions(int count, string batchNo)
    {
        var questions = new List<Question>(count);
        for (var i = 0; i < count; i++)
            questions.Add(new Question
            {
                QuestionNo = $"BQ-{Guid.NewGuid():N}",
                Title = $"批量插入试题-{i}",
                ImportBatchNo = batchNo
            });
        return questions;
    }
}
