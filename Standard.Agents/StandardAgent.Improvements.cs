// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Brokers.Skills;

namespace Standard.Agents;

// The seam self-improvement (SPEC.md §4.16) works through, internal so the public surface does
// not grow for it: which skill folders the agent reads, a way to run it on other folders without
// its memory, and a sibling that thinks with the same brain and nothing else. The skills are the
// part a version may rewrite; the brain, the tools, the guardians, the perimeter and the limits
// stay this agent's own, so no candidate can reach them.
public sealed partial class StandardAgent
{
    // The skill folders, in registration order, as absolute paths. Empty when the agent has none.
    internal IReadOnlyList<string> SkillFolders
    {
        get
        {
            lock (this.compositionLock)
            {
                return [.. this.skillSources.OfType<FileSkillBroker>().Select(source => source.SkillsPath)];
            }
        }
    }

    // Whether a skill source is something other than a folder (a registry, code), which no
    // version can copy or rewrite.
    internal bool HasSkillsBeyondFolders
    {
        get
        {
            lock (this.compositionLock)
            {
                return this.skillSources.Any(source => source is not FileSkillBroker);
            }
        }
    }

    internal bool MemoryDisabled
    {
        get
        {
            lock (this.compositionLock)
            {
                return this.memoryDisabled;
            }
        }
    }

    // Replaces every folder skill source with these folders, in order, keeping the other
    // sources; the agent is composed afresh on its next run.
    internal StandardAgent ReplaceSkillFolders(IReadOnlyList<string> folders, bool memoryDisabled) =>
        Set(() =>
        {
            List<ISkillBroker> kept = [.. this.skillSources.Where(source => source is not FileSkillBroker)];
            this.skillSources.Clear();
            this.skillSources.AddRange(folders.Select(folder => new FileSkillBroker(folder)));
            this.skillSources.AddRange(kept);
            this.memoryDisabled = memoryDisabled;
        });

    // A new agent with this agent's brain and its limits and nothing else: no skills, tools,
    // guardians, knowledge or memory. It answers; it acts on nothing.
    internal StandardAgent BrainOnly()
    {
        lock (this.compositionLock)
        {
            var sibling = new StandardAgent
            {
                brainSettings = this.brainSettings,
                generatorBroker = this.generatorBroker,
                generatorBrokerV1 = this.generatorBrokerV1,
                nativeBrainSource = this.nativeBrainSource,
                httpHandlerSource = this.httpHandlerSource,
                maxTurns = this.maxTurns,
                budget = this.budget,
                usageBroker = this.usageBroker,
                resilienceBroker = this.resilienceBroker,
                memoryDisabled = true
            };

            return sibling;
        }
    }
}
