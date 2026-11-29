// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

namespace Standard.Agents.Conformance;

// One signal a run must carry (SPEC.md §4.14.2). Only the fields an entry names are checked: a
// kind alone asserts the decision was said; subjects, when present, must match exactly and in
// order; reason must match; hasCallId says whether the signal carries the model's call id.
[System.Text.Json.Serialization.JsonUnmappedMemberHandling(
    System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow)]
public sealed record SignalExpectation(
    string Kind,
    List<string>? Subjects = null,
    string? Reason = null,
    bool? HasCallId = null);
