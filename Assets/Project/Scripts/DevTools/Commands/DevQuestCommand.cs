using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using CGD.Quests;

namespace CGD.DevTools
{
    // /quest: inspect quest progress or jump a quest to a step.
    internal sealed class DevQuestCommand
    {
        private static readonly string[] Verbs = { "list", "start", "step", "complete" };

        private readonly QuestTracker _quests;

        public DevQuestCommand(QuestTracker quests) => _quests = quests;

        public void Register(DevConsole console) =>
            console.Register("quest", "list | start <q> | step <q> <n> | complete <q>", "Inspect or jump quest progress", Run,
                example: "/quest step main 2", complete: Options);

        private IEnumerable<string> Options(string[] previous, int index)
        {
            if (index == 0) return Verbs;
            if (index != 1 || _quests == null || DevArgs.Is(previous[0], "list")) return null;

            return _quests.Log.Quests.Select(q => DevCatalog.Token(q.Definition, d => d.Title));
        }

        private string Run(string[] args)
        {
            if (args.Length < 1) throw new UsageException();
            if (!DevArgs.Need(_quests, "QuestTracker", out string missing)) return missing;

            QuestLog log = _quests.Log;
            if (DevArgs.Is(args[0], "list")) return List(log);
            if (args.Length < 2) throw new UsageException();

            QuestProgress quest = FindQuest(log, args[1], out string error);
            if (quest == null) return error;
            QuestDefinition definition = quest.Definition;

            if (DevArgs.Is(args[0], "start"))
                return log.SkipTo(definition, 0) ? $"Started {definition.Title}." : "Couldn't start it.";

            if (DevArgs.Is(args[0], "complete"))
                return log.SkipTo(definition, int.MaxValue) ? $"Completed {definition.Title}." : "Couldn't complete it.";

            if (DevArgs.Is(args[0], "step"))
            {
                if (args.Length < 3) throw new UsageException();
                int step = Mathf.Max(0, DevArgs.Int(args[2]));
                log.SkipTo(definition, step);
                return $"{definition.Title} now at objective {step} ({quest.State}).";
            }

            throw new UsageException();
        }

        private static string List(QuestLog log)
        {
            if (log.Quests.Count == 0) return "No quests registered.";

            var text = new StringBuilder();
            foreach (QuestProgress quest in log.Quests)
            {
                text.Append(quest.Definition.name).Append("  [").Append(quest.State).Append("]  ").Append(quest.Definition.Title).Append('\n');
                for (int i = 0; i < quest.Objectives.Count; i++)
                {
                    ObjectiveProgress o = quest.Objectives[i];
                    text.Append("   ").Append(i).Append(": ").Append(o.Definition.Description)
                        .Append(' ').Append(o.Count).Append('/').Append(o.Definition.RequiredCount).Append('\n');
                }
            }
            return text.ToString().TrimEnd();
        }

        private static QuestProgress FindQuest(QuestLog log, string query, out string error)
        {
            var definitions = new QuestDefinition[log.Quests.Count];
            for (int i = 0; i < definitions.Length; i++) definitions[i] = log.Quests[i].Definition;

            QuestDefinition found = DevCatalog.Find(definitions, query, d => d.Title, out error);
            return found != null ? log.Get(found) : null;
        }
    }
}
