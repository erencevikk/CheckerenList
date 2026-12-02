namespace CheckerenList.Core;

public enum NoticeKind { Offer, Item, Complete, Expired, AllSkipped }

/// <summary>What the corner notification shows right now.</summary>
/// <param name="Challenge">What the copilot reads; the checklist's title for an offer.</param>
/// <param name="Response">What the pilot is expected to say; every possible answer when there are several.</param>
public sealed record Notice(NoticeKind Kind, string ListId, string Checklist, int Number = 0, int Total = 0,
    string Challenge = "", string Response = "", bool Holding = false, bool Mismatch = false);

/// <summary>
/// Decides whether there is anything to notify about. A notification is there only while it matters: an open item
/// or a waiting checklist stays, "complete" and "too late" go away by themselves after a few seconds.
/// </summary>
public sealed class NoticeBoard
{
    public const double LingerSeconds = 5;
    private RunState previous = RunState.Stopped;
    private ChecklistDefinition? previousList;
    private string previousMessage = "";
    private Notice? passing;
    private DateTimeOffset passingUntil;

    public Notice? Next(CopilotEngine engine, ChecklistDefinition? offer, DateTimeOffset now)
    {
        var state = engine.State;
        var list = engine.Checklist;
        if (list is not null && (state != previous || !ReferenceEquals(list, previousList) || engine.Message != previousMessage))
        {
            // Only what was seen happening: a checklist found already finished is not news.
            if (state is RunState.Completed or RunState.AllSkipped && previous is RunState.Running or RunState.Holding &&
                ReferenceEquals(list, previousList))
                Pass(new(state == RunState.AllSkipped ? NoticeKind.AllSkipped : NoticeKind.Complete,
                    list.Id, list.Title, engine.Items.Count, engine.Items.Count), now);
            else if (state == RunState.Stopped && engine.Message.StartsWith("expired:") && !previousMessage.StartsWith("expired:"))
                Pass(new(NoticeKind.Expired, list.Id, list.Title), now);
        }
        previous = state;
        previousList = list;
        previousMessage = engine.Message;

        if (engine.Active && engine.Current?.Item is { } item && list is not null)
        {
            passing = null;
            return new(NoticeKind.Item, list.Id, list.Title, engine.Index + 1, engine.Items.Count, item.Challenge,
                item.Options.Count > 0 ? string.Join(" / ", item.Options.Select(o => o.Response)) : item.Response,
                state == RunState.Holding, engine.Message == "mismatch");
        }
        if (passing is not null && now < passingUntil) return passing;
        passing = null;
        return offer is null ? null : new(NoticeKind.Offer, offer.Id, offer.Title, Challenge: offer.Title);
    }

    private void Pass(Notice notice, DateTimeOffset now)
    {
        passing = notice;
        passingUntil = now.AddSeconds(LingerSeconds);
    }

    public void Clear()
    {
        passing = null;
        previous = RunState.Stopped;
        previousList = null;
        previousMessage = "";
    }
}
