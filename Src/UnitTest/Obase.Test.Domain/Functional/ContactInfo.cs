/*
┌──────────────────────────────────────────────────────────────┐
│　描   述：联系人及其复杂属性（用于复杂属性为空的回归测试）.
│　作   者：Obase开发团队
│　版权所有：武汉乐程软工科技有限公司
│　创建时间：2026-12-11 09:00:00
└──────────────────────────────────────────────────────────────┘
*/

namespace Obase.Test.Domain.Functional
{
    /// <summary>
    ///     联系方式 作为复杂属性使用
    /// </summary>
    public class ContactDetail
    {
        /// <summary>
        ///     街道
        /// </summary>
        public string Street { get; set; }

        /// <summary>
        ///     城市
        /// </summary>
        public string City { get; set; }

        /// <summary>
        ///     邮政编码
        /// </summary>
        public string Postcode { get; set; }
    }

    /// <summary>
    ///     联系人 含一个引用类型的复杂属性
    /// </summary>
    public class ContactPerson
    {
        /// <summary>
        ///     唯一标识
        /// </summary>
        public int Id { get; set; }

        /// <summary>
        ///     姓名
        /// </summary>
        public string Name { get; set; }

        /// <summary>
        ///     联系方式 复杂属性
        /// </summary>
        public ContactDetail Contact { get; set; }

        /// <summary>
        ///     返回字符串表示形式
        /// </summary>
        /// <returns></returns>
        public override string ToString()
        {
            return Contact == null
                ? $"ContactPerson:{{Id-{Id},Name-\"{Name}\",Contact-null}}"
                : $"ContactPerson:{{Id-{Id},Name-\"{Name}\",Contact-{{Street-\"{Contact.Street}\",City-\"{Contact.City}\",Postcode-\"{Contact.Postcode}\"}}}}";
        }
    }
}
