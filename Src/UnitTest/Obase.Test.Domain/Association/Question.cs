/*
┌──────────────────────────────────────────────────────────────┐
│　描   述：试题与选项（批量插入导入场景的域类型）.
│　作   者：Obase开发团队
│　版权所有：武汉乐程软工科技有限公司
│　创建时间：2026-12-11 09:00:00
└──────────────────────────────────────────────────────────────┘
*/

namespace Obase.Test.Domain.Association
{
    /// <summary>
    ///     试题
    /// </summary>
    public class Question
    {
        /// <summary>
        ///     唯一标识 自增主键
        /// </summary>
        public int Id { get; set; }

        /// <summary>
        ///     试题编号 业务键
        /// </summary>
        public string QuestionNo { get; set; }

        /// <summary>
        ///     题干
        /// </summary>
        public string Title { get; set; }

        /// <summary>
        ///     导入批号 用于兜底回读方案
        /// </summary>
        public string ImportBatchNo { get; set; }

        /// <summary>
        ///     返回字符串表示形式
        /// </summary>
        /// <returns></returns>
        public override string ToString()
        {
            return $"Question:{{Id-{Id},QuestionNo-\"{QuestionNo}\",Title-\"{Title}\",ImportBatchNo-\"{ImportBatchNo}\"}}";
        }
    }

    /// <summary>
    ///     试题选项 外键列在选项表自身
    /// </summary>
    public class QuestionOption
    {
        /// <summary>
        ///     唯一标识 自增主键
        /// </summary>
        public int Id { get; set; }

        /// <summary>
        ///     所属试题的标识 外键
        /// </summary>
        public int QuestionId { get; set; }

        /// <summary>
        ///     选项标识(A/B/C/D)
        /// </summary>
        public string OptionKey { get; set; }

        /// <summary>
        ///     选项内容
        /// </summary>
        public string Content { get; set; }

        /// <summary>
        ///     所属试题 导航属性
        /// </summary>
        public Question Question { get; set; }

        /// <summary>
        ///     返回字符串表示形式
        /// </summary>
        /// <returns></returns>
        public override string ToString()
        {
            return $"QuestionOption:{{Id-{Id},QuestionId-{QuestionId},OptionKey-\"{OptionKey}\",Content-\"{Content}\"}}";
        }
    }
}
