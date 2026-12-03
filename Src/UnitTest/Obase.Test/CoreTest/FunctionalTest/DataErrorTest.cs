using System;
using System.Linq;
using Obase.Core;
using Obase.Providers.Sql;
using Obase.Test.Configuration;
using Obase.Test.Domain.Association;
using Obase.Test.Domain.Functional.DataError;

namespace Obase.Test.CoreTest.FunctionalTest;

/// <summary>
///     数据错误(关联引用是一对一 但数据是一对多)的关联测试
/// </summary>
[TestFixture]
public class DataErrorTest
{
    /// <summary>
    ///     不存在的学校标识 用于构造外键指向不存在数据的数据错误场景
    /// </summary>
    private const long NotExistSchoolId = 999999L;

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
            context.CreateSet<DataErrorStudent>().Delete(p => p.StudentId >= 0);
            context.CreateSet<DataErrorStudentInfo>().Delete(p => p.StudentInfoId >= 0);
            context.CreateSet<Class>().Delete(p => p.SchoolId == NotExistSchoolId);

            //加入测试数据
            var stu = new DataErrorStudent
            {
                StudentId = 1,
                Name = "小1"
            };
            //添加3个学生信息
            for (var i = 1; i < 3; i++)
            {
                context.Attach(stu);
                var studentInfo = new DataErrorStudentInfo
                {
                    Background = $"普通{i}",
                    Description = $"普普通通{i}",
                    StudentId = 1,
                    StudentInfoId = i
                };
                context.Attach(studentInfo);
            }

            //添加一个班级 其学校标识在数据库中不存在 用于测试包含不存在的关联引用时的查询
            context.Attach(new Class
            {
                Name = "数据错误的班级",
                SchoolId = NotExistSchoolId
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
            context.CreateSet<DataErrorStudent>().Delete(p => p.StudentId >= 0);
            context.CreateSet<DataErrorStudentInfo>().Delete(p => p.StudentInfoId >= 0);
            context.CreateSet<Class>().Delete(p => p.SchoolId == NotExistSchoolId);
        }
    }

    /// <summary>
    ///     测试错误数据
    ///     关联引用是一对一 但数据是一对多
    /// </summary>
    [TestCaseSource(typeof(TestCaseSourceConfigurationManager),
        nameof(TestCaseSourceConfigurationManager.DataSourceTestCases))]
    public void Test(EDataSource dataSource)
    {
        var context = ContextUtils.CreateContext(dataSource);
        //加载一对一关联
        var student = context.CreateSet<DataErrorStudent>().Include(p => p.StudentInfo).FirstOrDefault();
        //此时不为空
        Assert.That(student, Is.Not.Null);
        Assert.That(student.StudentInfo, Is.Not.Null);
        //随意修改一个属性
        student.Name = "小X";
        //保存
        context.SaveChanges();

        //此时 DataErrorStudentInfo中StudentId为1的 仍然有多个 没有被关联解除
        var count = context.CreateSet<DataErrorStudentInfo>().Count(p => p.StudentId == 1);
        //仍然有两个
        Assert.That(count, Is.EqualTo(2));

        //使用无法转换的字符串进行查询
        const string str = "a-b-c";

        var exception1 = Assert.Throws<InvalidOperationException>(() =>
        {
            context = ContextUtils.CreateContext(dataSource);
            //查询学生
            student = context.CreateSet<DataErrorStudent>().Include(p => p.StudentInfo)
                .FirstOrDefault(p => p.StudentId == Convert.ToInt64(str));
        }, "应抛出异常:求值失败,请参考内部异常信息调整表达式.");

        Assert.That(exception1, Is.Not.Null);
        Assert.That(exception1.Message, Contains.Substring("求值失败,请参考内部异常信息调整表达式."));

        //新建一个关联 但是不附加新对象
        context = ContextUtils.CreateContext(dataSource);

        //加入一个DataErrorStudent
        var stu = new DataErrorStudent
        {
            StudentId = 4,
            Name = "小4"
        };
        //附加
        context.Attach(stu);
        //加入一个DataErrorStudentInfo 但是不附加
        var studentInfo = new DataErrorStudentInfo
        {
            Background = "普通4",
            Description = "普普通通4",
            StudentId = 4,
            StudentInfoId = 4
        };
        //建立关联
        stu.StudentInfo = studentInfo;

        //保存
        var exception2 = Assert.Throws<ArgumentException>(() => context.SaveChanges(), "应抛出异常:发生了伴随关联保存错误:已建立了伴随关联,但参与该关联的关联端对象中存在没有附加到上下文的对象,请检查以下类型的新对象有没有正确的附加:DataErrorStudentInfo.");

        Assert.That(exception2, Is.Not.Null);
        Assert.That(exception2.Message, Contains.Substring("发生了伴随关联保存错误:已建立了伴随关联,但参与该关联的关联端对象中存在没有附加到上下文的对象,请检查以下类型的新对象有没有正确的附加:DataErrorStudentInfo."));

        //关联引用的外键指向一个不存在的数据 查询时包含该关联引用
        context = ContextUtils.CreateContext(dataSource);
        //查询学校标识在数据库中不存在的班级 并包含学校引用
        var @class = context.CreateSet<Class>()
            .Include(p => p.School)
            .FirstOrDefault(p => p.SchoolId == NotExistSchoolId);
        //班级本身能查到
        Assert.That(@class, Is.Not.Null);
        Assert.That(@class.SchoolId, Is.EqualTo(NotExistSchoolId));
        //学校标识在数据库中不存在 关联引用应为null 而不是抛出异常
        Assert.That(@class.School, Is.Null);
    }
}
