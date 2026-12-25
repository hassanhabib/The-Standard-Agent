// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Brokers.Skills;
using Standard.Agents.Tools;

namespace Standard.Agents;

// The seam self-improvement (SPEC.md §4.16) works through, internal so the public surface does
// not grow for it: which skill folders the agent reads, a way to run it on other folders without
// its memory, and a sibling that thinks with the same brain and nothing else. What a version may
// carry is the agent's shape (its skill folders, the tools compiled from its own code, the model
// its brain runs, §4.17); the host's tools, the guardians, the perimeter and the limits stay this
// agent's own, so no candidate can reach them.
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

    // The tools compiled from the agent's own code (SPEC.md §4.17), kept apart from the host's.
    private IReadOnlyList<ITool> ownCodeTools = [];

    // The model the brain runs, when the brain is one this agent can swap: a Brain(url, key,
    // model). Null for a delegate, a custom broker or a native brain.
    internal string? BrainModel
    {
        get
        {
            lock (this.compositionLock)
            {
                return this.generatorBroker is null && this.nativeBrainSource is null
                    && this.generatorBrokerV1 is null
                        ? this.brainSettings?.Model
                        : null;
            }
        }
    }

    // The names the host's own tools hold, which no code the agent writes may take.
    internal IReadOnlyList<string> HostToolNames
    {
        get
        {
            lock (this.compositionLock)
            {
                return [.. this.tools.Except(this.ownCodeTools).Select(tool => tool.Name), "remember"];
            }
        }
    }

    // Everything a version carries, as the agent runs it now.
    internal AgentShape Shape
    {
        get
        {
            lock (this.compositionLock)
            {
                return new AgentShape(SkillFolders, this.ownCodeTools, BrainModel, this.memoryDisabled);
            }
        }
    }

    // Puts a version's shape on. The endpoint and the key of the brain never change with its
    // model, and the host's own tools are never replaced; the agent is composed afresh.
    internal StandardAgent Reshape(AgentShape shape)
    {
        ReplaceSkillFolders(shape.SkillFolders, shape.MemoryDisabled);

        return Set(() =>
        {
            this.tools.RemoveAll(tool => this.ownCodeTools.Contains(tool));
            this.tools.AddRange(shape.CodeTools);
            this.ownCodeTools = shape.CodeTools;

            if (shape.Model is not null && this.brainSettings is not null)
            {
                this.brainSettings = this.brainSettings with { Model = shape.Model };
            }
        });
    }

    // A new agent with this agent's brain and its limits and nothing else: no skills, tools,
    // guardians, knowledge or memory. It answers; it acts on nothing. A version that swapped its
    // brain improves with the brain it swapped to.
    internal StandardAgent BrainOnly(string? model = null)
    {
        lock (this.compositionLock)
        {
            var sibling = new StandardAgent
            {
                brainSettings = model is null || this.brainSettings is null
                    ? this.brainSettings
                    : this.brainSettings with { Model = model },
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

// What a version of an agent changes on the agent that runs it (SPEC.md §4.17).
internal sealed record AgentShape(
    IReadOnlyList<string> SkillFolders,
    IReadOnlyList<ITool> CodeTools,
    string? Model,
    bool MemoryDisabled);
