/*
┌──────────────────────────────────────────────────────────────┐
│　描   述：Lambda调用表达式归一化器.
│　作   者：Obase开发团队
│　版权所有：武汉乐程软工科技有限公司
│　创建时间：2027-01-02 17:30:00
└──────────────────────────────────────────────────────────────┘
*/

using System;
using System.Collections.Generic;
using System.Linq.Expressions;

namespace Obase.Core.Common
{
    /// <summary>
    ///     将表达式中以内联 Lambda 为目标的 InvocationExpression 归一化为内联后的表达式。
    /// </summary>
    public class LambdaInvocationNormalizer : ExpressionVisitor
    {
        /// <summary>
        ///     归一化一个 Lambda 表达式中的 InvocationExpression。
        /// </summary>
        /// <param name="lambda">要归一化的 Lambda 表达式。</param>
        /// <returns>归一化后的 Lambda 表达式；不含可内联调用时返回原实例。</returns>
        public static LambdaExpression Normalize(LambdaExpression lambda)
        {
            if (lambda == null) return null;
            var body = new LambdaInvocationNormalizer().Visit(lambda.Body);
            if (ReferenceEquals(body, lambda.Body)) return lambda;
            return Expression.Lambda(lambda.Type, body, lambda.Name, lambda.TailCall, lambda.Parameters);
        }

        /// <summary>
        ///     归一化表达式中的 InvocationExpression。
        /// </summary>
        /// <param name="expression">要归一化的表达式。</param>
        /// <returns>归一化后的表达式。</returns>
        public static Expression Normalize(Expression expression)
        {
            if (expression == null) return null;
            return new LambdaInvocationNormalizer().Visit(expression);
        }

        /// <summary>
        ///     访问调用表达式。当调用目标是内联 Lambda 时，用实参替换形参并内联其主体。
        /// </summary>
        /// <param name="node">要访问的表达式树节点。</param>
        /// <returns>归一化后的表达式。</returns>
        protected override Expression VisitInvocation(InvocationExpression node)
        {
            if (node.Expression is LambdaExpression lambda)
            {
                if (lambda.Parameters.Count != node.Arguments.Count)
                    throw new ArgumentException(
                        $"调用Lambda表达式时实参数量与形参数量不一致：期望{lambda.Parameters.Count}个，实际{node.Arguments.Count}个。",
                        nameof(node));

                var map = new Dictionary<ParameterExpression, Expression>();
                for (var i = 0; i < lambda.Parameters.Count; i++)
                {
                    var argument = Visit(node.Arguments[i]);
                    var parameterType = lambda.Parameters[i].Type;
                    if (argument.Type != parameterType && !parameterType.IsAssignableFrom(argument.Type))
                        throw new ArgumentException(
                            $"调用Lambda表达式时第{i + 1}个实参类型{argument.Type}与形参类型{parameterType}不兼容。",
                            nameof(node));
                    map[lambda.Parameters[i]] = argument;
                }

                var body = ParameterReplacer.Replace(map, lambda.Body);
                //继续访问替换后的主体，以处理嵌套的内联调用
                return Visit(body);
            }

            return base.VisitInvocation(node);
        }

        /// <summary>
        ///     参数替换访问器。
        /// </summary>
        private sealed class ParameterReplacer : ExpressionVisitor
        {
            /// <summary>
            ///     参数替换映射。
            /// </summary>
            private readonly Dictionary<ParameterExpression, Expression> _map;

            /// <summary>
            ///     初始化参数替换访问器。
            /// </summary>
            /// <param name="map">参数替换映射。</param>
            private ParameterReplacer(Dictionary<ParameterExpression, Expression> map)
            {
                _map = map;
            }

            /// <summary>
            ///     替换表达式中的参数。
            /// </summary>
            /// <param name="map">参数替换映射。</param>
            /// <param name="expression">要替换的表达式。</param>
            /// <returns>替换后的表达式。</returns>
            public static Expression Replace(Dictionary<ParameterExpression, Expression> map, Expression expression)
            {
                return new ParameterReplacer(map).Visit(expression);
            }

            /// <summary>
            ///     访问参数表达式。
            /// </summary>
            /// <param name="node">要访问的表达式树节点。</param>
            /// <returns>替换后的表达式或原参数。</returns>
            protected override Expression VisitParameter(ParameterExpression node)
            {
                return _map.TryGetValue(node, out var replacement) ? replacement : base.VisitParameter(node);
            }
        }
    }
}
