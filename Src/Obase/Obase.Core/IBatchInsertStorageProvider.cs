/*
┌──────────────────────────────────────────────────────────────┐
│　描   述：批量插入能力接口.
│　作   者：Obase开发团队
│　版权所有：武汉乐程软工科技有限公司
│　创建时间：2026-12-11 09:00:00
└──────────────────────────────────────────────────────────────┘
*/

using System;
using System.Collections.Generic;
using Obase.Core.MappingPipeline;
using Obase.Core.Odm;
using Obase.Core.Saving;

namespace Obase.Core
{
    /// <summary>
    ///     批量插入能力接口。存储提供程序实现此接口后,保存层会在支持时走批量路径,否则降级为逐对象单条插入。
    /// </summary>
    public interface IBatchInsertStorageProvider
    {
        /// <summary>
        ///     指示当前存储提供程序在该对象类型与选项下是否支持批量插入。
        ///     返回false时上层走降级路径(逐对象单条插入),不视为错误。
        /// </summary>
        /// <param name="objectType">对象类型。</param>
        /// <param name="options">批量插入选项。</param>
        /// <returns>支持时为true,否则为false。</returns>
        bool SupportsBatchInsert(ObjectType objectType, BatchInsertOptions options);

        /// <summary>
        ///     执行批量插入。
        /// </summary>
        /// <param name="objectType">对象类型,批次内所有对象的类型必须完全相同。</param>
        /// <param name="objects">要插入的对象集合。</param>
        /// <param name="options">批量插入选项。</param>
        /// <param name="preexecutionCallback">执行存储指令前回调的方法。</param>
        /// <param name="postexecutionCallback">执行存储指令后回调的方法。</param>
        /// <returns>批量插入结果(受影响行数与取回的标识)。</returns>
        BatchInsertResult BatchInsert(ObjectType objectType, IList<object> objects, BatchInsertOptions options,
            Action<PreExecuteCommandEventArgs> preexecutionCallback,
            Action<PostExecuteCommandEventArgs> postexecutionCallback);
    }
}
