/*
┌──────────────────────────────────────────────────────────────┐
│　描   述：批量插入的元数据.
│　作   者：Obase开发团队
│　版权所有：武汉乐程软工科技有限公司
│　创建时间：2026-12-11 09:00:00
└──────────────────────────────────────────────────────────────┘
*/

using System;
using System.Collections.Generic;
using System.Linq;
using Obase.Core.Odm;
using Attribute = Obase.Core.Odm.Attribute;

namespace Obase.Core.Saving
{
    /// <summary>
    ///     批量插入的元数据:目标表、列集合与自增键信息。
    ///     列集合与单条插入路径(ObjectMapper/AttributeMapper)的规则保持一致。
    /// </summary>
    public sealed class BatchInsertMetadata
    {
        /// <summary>
        ///     创建批量插入元数据实例。
        /// </summary>
        private BatchInsertMetadata(string targetTable, List<BatchInsertColumn> columns, bool hasSelfIncreasedKey,
            string keyTargetField, Type keyType, int keyIndex)
        {
            TargetTable = targetTable;
            Columns = columns;
            HasSelfIncreasedKey = hasSelfIncreasedKey;
            KeyTargetField = keyTargetField;
            KeyType = keyType;
            KeyIndex = keyIndex;
        }

        /// <summary>
        ///     获取目标表名。
        /// </summary>
        public string TargetTable { get; }

        /// <summary>
        ///     获取参与插入的列集合(顺序即SQL中的列顺序)。
        /// </summary>
        public IReadOnlyList<BatchInsertColumn> Columns { get; }

        /// <summary>
        ///     获取一个值,该值指示是否存在自增主键。
        /// </summary>
        public bool HasSelfIncreasedKey { get; }

        /// <summary>
        ///     获取自增主键的目标字段名,无自增主键时为null。
        /// </summary>
        public string KeyTargetField { get; }

        /// <summary>
        ///     获取自增主键的类型,无自增主键时为null。
        /// </summary>
        public Type KeyType { get; }

        /// <summary>
        ///     获取自增主键在列集合中的下标,未参与时不小于0。
        /// </summary>
        public int KeyIndex { get; }

        /// <summary>
        ///     为指定的对象类型创建批量插入元数据。
        /// </summary>
        /// <param name="objectType">对象类型。</param>
        /// <returns>批量插入元数据。</returns>
        public static BatchInsertMetadata Create(ObjectType objectType)
        {
            if (objectType == null) throw new ArgumentNullException(nameof(objectType));

            var columns = new List<BatchInsertColumn>();
            string keyTargetField = null;
            Type keyType = null;
            var keyIndex = -1;
            var hasSelfIncreasedKey = false;

            //排序键与ObjectMapper一致:按元素类型排序
            foreach (var element in objectType.Elements.OrderBy(p => p.ElementType))
            {
                if (element is Attribute attr)
                {
                    //与AttributeMapper.Select一致:库自动生成的值不参与
                    if (attr.DbGenerateValue) continue;
                    //与AttributeMapper.Map一致:外键保证机制定义的属性不参与
                    if (attr.IsForeignKeyDefineMissing) continue;

                    if (attr.IsComplex)
                    {
                        //与AttributeMapper.Map/MappComplexAttribute一致:展开全部子属性
                        var complex = (ComplexAttribute)attr;
                        var connector = complex.MappingConnectionChar == char.MinValue
                            ? string.Empty
                            : $"{complex.TargetField}{complex.MappingConnectionChar}";
                        var complexAttribute = attr;
                        foreach (var subAttribute in complex.ComplexType.Attributes)
                        {
                            var sub = subAttribute;
                            var field = $"{connector}{sub.TargetField}";
                            columns.Add(new BatchInsertColumn(field, o =>
                            {
                                var complexValue = complexAttribute.ValueGetter.GetValue(o);
                                //复杂属性为null时各子列写NULL
                                return complexValue == null ? null : sub.ValueGetter.GetValue(complexValue);
                            }));
                        }

                        continue;
                    }

                    columns.Add(new BatchInsertColumn(attr.TargetField, attr.ValueGetter.GetValue));
                }
                else if (element is AssociationEnd end)
                {
                    //只有独立映射的关联型,关联端外键才是本表自己的列
                    if (!(objectType is AssociationType associationType) || !associationType.Independent) continue;

                    foreach (var mapping in end.Mappings)
                    {
                        var keyAttribute = mapping.KeyAttribute;
                        var associationEnd = end;
                        columns.Add(new BatchInsertColumn(mapping.TargetField,
                            o => associationEnd.GetKeyAttributeValue(o, keyAttribute)));
                    }
                }
            }

            if (objectType is EntityType entityType && entityType.KeyIsSelfIncreased &&
                entityType.KeyFields.Count > 0)
            {
                keyTargetField = entityType.KeyFields[0];
                keyType = entityType.FindAttributeByTargetField(keyTargetField)?.DataType;
                keyIndex = columns.FindIndex(p => p.TargetField == keyTargetField);
                //自增键排除了DbGenerateValue,keyIndex通常为-1
                hasSelfIncreasedKey = true;
            }

            return new BatchInsertMetadata(objectType.TargetTable, columns, hasSelfIncreasedKey, keyTargetField,
                keyType, keyIndex);
        }
    }
}
