using System;
using System.Collections.Generic;
using System.Linq;
using Dialect.Blackboards;

namespace Dialect.Editor
{
    static class DialectBlackboardValidator
    {
        public static void Validate(DialectGraph graph, Action<string, DialectBlackboard> report)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            ValidateLocalVariables(graph, ids, names, report);

            var boards = new HashSet<DialectBlackboard>();
            foreach (var board in graph.Blackboards)
            {
                if (board == null) report("A linked blackboard is missing.", null);
                else if (!boards.Add(board)) report($"Blackboard '{board.name}' is linked more than once.", board);
                else ValidateBoard(board, ids, names, report);
            }
        }

        static void ValidateLocalVariables(DialectGraph graph, ISet<string> ids, ISet<string> names,
            Action<string, DialectBlackboard> report)
        {
            foreach (var variable in graph.GetVariables())
            {
                if (!ids.Add(variable.ID.ToString())) report($"Local variable '{variable.Name}' has a duplicate ID.", null);
                if (string.IsNullOrWhiteSpace(variable.Name)) report("A local variable has an empty name.", null);
                else if (!names.Add(variable.Name)) report($"Local variable name '{variable.Name}' is duplicated.", null);
                if (!DialectValueCompiler.TryCreateValue(variable, out _))
                    report(DialectValueCompiler.UnsupportedVariable(variable), null);
            }
        }

        static void ValidateBoard(DialectBlackboard board, ISet<string> ids, ISet<string> names,
            Action<string, DialectBlackboard> report)
        {
            var problems = new List<string>();
            board.GetDiagnostics(problems);
            foreach (var problem in problems) report($"{board.name}: {problem}", board);

            var variables = board.Variables.Where(variable => variable != null).ToList();
            foreach (var variable in variables)
            {
                if (ids.Contains(variable.Id))
                    report($"{board.name}: Variable ID '{variable.Id}' is already used in this graph.", board);
                if (names.Contains(variable.Name))
                    report($"{board.name}: Variable name '{variable.Name}' is already used in this graph.", board);
            }
            ids.UnionWith(variables.Select(variable => variable.Id).Where(id => !string.IsNullOrWhiteSpace(id)));
            names.UnionWith(variables.Select(variable => variable.Name).Where(name => !string.IsNullOrWhiteSpace(name)));
        }
    }
}
