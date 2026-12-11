/*
┌──────────────────────────────────────────────────────────────┐
│　描   述：复杂属性为空时保存的回归测试.
│　作   者：Obase开发团队
│　版权所有：武汉乐程软工科技有限公司
│　创建时间：2026-12-11 09:00:00
└──────────────────────────────────────────────────────────────┘
*/

using System.Linq;
using NUnit.Framework;
using Obase.Providers.Sql;
using Obase.Test.Configuration;
using Obase.Test.Domain.Functional;

namespace Obase.Test.CoreTest.FunctionalTest;

/// <summary>
///     复杂属性为空时保存的回归测试
///     复杂属性值为空时,保存不应抛出空引用异常,对应的子字段应写入空值
/// </summary>
[TestFixture]
public class ComplexAttributeNullTest
{
    /// <summary>
    ///     清理冗余数据
    /// </summary>
    [OneTimeSetUp]
    public void SetUp()
    {
        foreach (var dataSource in TestCaseSourceConfigurationManager.DataSources)
        {
            var context = ContextUtils.CreateContext(dataSource);
            context.CreateSet<ContactPerson>().Delete(p => p.Id > 0);
        }
    }

    /// <summary>
    ///     清理数据
    /// </summary>
    [OneTimeTearDown]
    public void Dispose()
    {
        foreach (var dataSource in TestCaseSourceConfigurationManager.DataSources)
        {
            var context = ContextUtils.CreateContext(dataSource);
            context.CreateSet<ContactPerson>().Delete(p => p.Id > 0);
        }
    }

    /// <summary>
    ///     复杂属性为空时保存 不抛异常 子字段写入空值
    /// </summary>
    [TestCaseSource(typeof(TestCaseSourceConfigurationManager),
        nameof(TestCaseSourceConfigurationManager.DataSourceTestCases))]
    public void Save_ComplexAttributeNull_WritesNull(EDataSource dataSource)
    {
        var context = ContextUtils.CreateContext(dataSource);

        var person = new ContactPerson { Name = "空复杂属性", Contact = null };
        context.Attach(person);
        //复杂属性为空时 保存不应抛出异常
        context.SaveChanges();

        Assert.That(person.Id, Is.GreaterThan(0));

        var saved = context.CreateSet<ContactPerson>().FirstOrDefault(p => p.Id == person.Id);
        Assert.That(saved, Is.Not.Null);
        Assert.That(saved.Name, Is.EqualTo("空复杂属性"));
        //所有子字段均为空
        Assert.That(saved.Contact == null || (saved.Contact.Street == null && saved.Contact.City == null &&
                                             saved.Contact.Postcode == null), Is.True);
    }

    /// <summary>
    ///     复杂属性不为空时仍按原逻辑写入各子字段
    /// </summary>
    [TestCaseSource(typeof(TestCaseSourceConfigurationManager),
        nameof(TestCaseSourceConfigurationManager.DataSourceTestCases))]
    public void Save_ComplexAttributeNotNull_WritesValues(EDataSource dataSource)
    {
        var context = ContextUtils.CreateContext(dataSource);

        var person = new ContactPerson
        {
            Name = "含复杂属性",
            Contact = new ContactDetail { Street = "某某街", City = "某某市", Postcode = "430000" }
        };
        context.Attach(person);
        context.SaveChanges();

        Assert.That(person.Id, Is.GreaterThan(0));

        var saved = context.CreateSet<ContactPerson>().FirstOrDefault(p => p.Id == person.Id);
        Assert.That(saved, Is.Not.Null);
        Assert.That(saved.Contact, Is.Not.Null);
        Assert.That(saved.Contact.Street, Is.EqualTo("某某街"));
        Assert.That(saved.Contact.City, Is.EqualTo("某某市"));
        Assert.That(saved.Contact.Postcode, Is.EqualTo("430000"));
    }
}
