/*
┌──────────────────────────────────────────────────────────────┐
│　描   述：有关联对象的批量插入导入场景测试(试题与选项).
│　作   者：Obase开发团队
│　版权所有：武汉乐程软工科技有限公司
│　创建时间：2026-12-11 09:00:00
└──────────────────────────────────────────────────────────────┘
*/

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Obase.Core.Saving;
using Obase.Providers.Sql;
using Obase.Test.Configuration;
using Obase.Test.Domain.Association;

namespace Obase.Test.CoreTest.AssociationTest;

/// <summary>
///     有关联对象的批量插入导入场景测试
///     3000道试题、每题4个选项:先批量插入试题并回填主键,再给选项设置试题主键后插入选项
/// </summary>
[TestFixture]
public class BatchInsertImportScenarioTest
{
    /// <summary>
    ///     试题数量
    /// </summary>
    private const int QuestionCount = 3000;

    /// <summary>
    ///     每题选项数量
    /// </summary>
    private const int OptionsPerQuestion = 4;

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
            context.CreateSet<QuestionOption>().Delete(p => p.Id > 0);
            context.CreateSet<Question>().Delete(p => p.Id > 0);
            context.CreateSet<Question>().Delete(p => p.ImportBatchNo != null);
        }
    }

    /// <summary>
    ///     两阶段导入:先批量插入试题并回填主键,再用原实例给选项设外键后插入选项
    /// </summary>
    [TestCaseSource(typeof(TestCaseSourceConfigurationManager),
        nameof(TestCaseSourceConfigurationManager.DataSourceTestCases))]
    public void ImportQuestionsAndOptionsTwoPhasesTest(EDataSource dataSource)
    {
        var context = ContextUtils.CreateContext(dataSource);
        //本夹具的两个用例共用两张表 每个用例开始前清空
        context.CreateSet<QuestionOption>().Delete(p => p.Id > 0);
        context.CreateSet<Question>().Delete(p => p.Id > 0);
        var batchNo = Guid.NewGuid().ToString("N");
        var questions = BuildQuestions(QuestionCount, batchNo);

        //整体原子性:两阶段共用一个外层事务
        context.BeginTransaction();

        //阶段一:主表批量插入 并要求回填主键
        var questionOptions = new BatchInsertOptions { IdentityRetrieval = EIdentityRetrieval.Auto };
        context.CreateSet<Question>().InsertRange(questions, questionOptions);
        context.SaveChanges();

        //回填后直接用原实例给子对象设外键
        Assert.That(questions.All(p => p.Id > 0), Is.True);
        Assert.That(questions.Select(p => p.Id).Distinct().Count(), Is.EqualTo(questions.Count));

        //阶段二:从表批量插入 外键来自回填的主键
        var options = new List<QuestionOption>(QuestionCount * OptionsPerQuestion);
        foreach (var question in questions)
        {
            var keys = new[] { "A", "B", "C", "D" };
            foreach (var key in keys)
                options.Add(new QuestionOption
                {
                    QuestionId = question.Id,
                    OptionKey = key,
                    Content = $"{question.QuestionNo}-{key}"
                });
        }

        context.CreateSet<QuestionOption>().InsertRange(options);
        context.SaveChanges();
        context.Commit();

        //校验主表数量
        Assert.That(context.CreateSet<Question>().Count(p => p.ImportBatchNo == batchNo),
            Is.EqualTo(QuestionCount));
        //校验从表数量
        Assert.That(context.CreateSet<QuestionOption>().Count(p => p.Id > 0),
            Is.EqualTo(QuestionCount * OptionsPerQuestion));
        //第一题与最后一题各4个选项 且外键正确
        var firstId = questions[0].Id;
        var lastId = questions[^1].Id;
        var firstOptions = context.CreateSet<QuestionOption>().Where(p => p.QuestionId == firstId).ToList();
        Assert.That(firstOptions.Count, Is.EqualTo(OptionsPerQuestion));
        Assert.That(firstOptions.Select(p => p.OptionKey).OrderBy(p => p).ToArray(),
            Is.EqualTo(new[] { "A", "B", "C", "D" }));
        Assert.That(context.CreateSet<QuestionOption>().Count(p => p.QuestionId == lastId),
            Is.EqualTo(OptionsPerQuestion));
        //没有外键为0的孤儿选项
        Assert.That(context.CreateSet<QuestionOption>().Count(p => p.QuestionId == 0), Is.EqualTo(0));
    }

    /// <summary>
    ///     兜底路径:主表不回填主键,落库后按批号回读,再用回读实例建关联
    /// </summary>
    [TestCaseSource(typeof(TestCaseSourceConfigurationManager),
        nameof(TestCaseSourceConfigurationManager.DataSourceTestCases))]
    public void ImportFallbackByReadBackNoneRetrievalTest(EDataSource dataSource)
    {
        var context = ContextUtils.CreateContext(dataSource);
        //本夹具的两个用例共用两张表 每个用例开始前清空
        context.CreateSet<QuestionOption>().Delete(p => p.Id > 0);
        context.CreateSet<Question>().Delete(p => p.Id > 0);
        var batchNo = Guid.NewGuid().ToString("N");
        const int count = 100;
        var questions = BuildQuestions(count, batchNo);

        //阶段一:不回填
        context.CreateSet<Question>().InsertRange(questions);
        context.SaveChanges();
        Assert.That(questions.All(p => p.Id == 0), Is.True);

        //回读:拿到带主键的实例
        var saved = context.CreateSet<Question>().Where(p => p.ImportBatchNo == batchNo).ToList();
        Assert.That(saved.Count, Is.EqualTo(count));
        var byNo = saved.ToDictionary(p => p.QuestionNo, p => p);

        //用回读实例建关联
        var options = new List<QuestionOption>();
        foreach (var question in questions)
        {
            var readBack = byNo[question.QuestionNo];
            Assert.That(readBack.Id, Is.GreaterThan(0));
            for (var i = 0; i < OptionsPerQuestion; i++)
                options.Add(new QuestionOption
                {
                    QuestionId = readBack.Id,
                    OptionKey = i.ToString(),
                    Content = $"{question.QuestionNo}-{i}"
                });
        }

        context.CreateSet<QuestionOption>().InsertRange(options);
        context.SaveChanges();

        //校验外键指向真实主键
        var sample = byNo.Values.First();
        Assert.That(context.CreateSet<QuestionOption>().Count(p => p.QuestionId == sample.Id),
            Is.EqualTo(OptionsPerQuestion));
        Assert.That(context.CreateSet<QuestionOption>().Count(p => p.QuestionId == 0), Is.EqualTo(0));
    }

    /// <summary>
    ///     构造试题
    /// </summary>
    private static List<Question> BuildQuestions(int count, string batchNo)
    {
        var questions = new List<Question>(count);
        for (var i = 0; i < count; i++)
            questions.Add(new Question
            {
                QuestionNo = $"Q{i}-{batchNo.Substring(0, 8)}",
                Title = $"第{i}题",
                ImportBatchNo = batchNo
            });
        return questions;
    }
}
