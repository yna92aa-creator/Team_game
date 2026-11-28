using System;

[Serializable]
public sealed class PlayerAnswer
{
    public const int FieldLimit = 2000;
    public const int TotalLimit = 5000;
    public string caseId, suspectId, motive, evidence, timeline;
    public string Field(string name) => name == "motive" ? motive : name == "evidence" ? evidence : timeline;
}