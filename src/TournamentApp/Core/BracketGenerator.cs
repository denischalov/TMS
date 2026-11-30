using TournamentApp.Data;
namespace TournamentApp.Core;

public class BracketGenerator
{
    private readonly TournamentRepository _repo;
    private static readonly Random Rng = new();
    public BracketGenerator(TournamentRepository repo) => _repo = repo;

public void InitializeTournament(int tournamentId)
{
    var tournament = _repo.GetTournament(tournamentId);
    switch (tournament.Format)
    {
        case TournamentFormat.RoundRobin: BuildRoundRobin(tournamentId); break;
        case TournamentFormat.SingleElimination: BuildSingleElimination(tournamentId); break;
        case TournamentFormat.DoubleElimination: BuildDoubleElimination(tournamentId); break;
    }
    StabilizeByes(tournamentId);   // единый идемпотентный проход для всех форматов
}
/// <summary>
/// Идемпотентная стабилизация свободных проходов. Полностью пересчитывает авто-bye
/// в сетке проигравших и гранд-финале: одиночный матч, все поставщики которого уже
/// разрешены (Finished/Bye), продвигает своего единственного участника дальше как bye.
/// Вызывается после генерации, записи и отмены результата — поэтому отмена корректно
/// разбирает каскад обратно. Стартовые bye 1-го раунда WB обрабатываются отдельно.
/// </summary>
public void StabilizeByes(int tournamentId)
{
    var roundInfo = _repo.GetRounds(tournamentId).ToDictionary(r => r.Id, r => (r.Bracket, r.RoundNumber));

    // Шаг А: сбросить ВСЕ авто-bye (они бывают только в Losers/Final — стартовые bye только в Winners, раунд 1).
    foreach (var m in _repo.GetMatches(tournamentId)
        .Where(x => roundInfo.TryGetValue(x.RoundId, out var i) && i.Bracket is BracketKind.Losers or BracketKind.Final && x.State == MatchState.Bye)
        .OrderBy(x => roundInfo[x.RoundId])
        .ToList())
    {
        if (m.WinnerParticipantId is int w && m.WinnerToMatchId is int tgt)
            UnplaceFromSlot(w, tgt);
        var st = (m.PlayerAId != null && m.PlayerBId != null) ? MatchState.Scheduled : MatchState.Pending;
        _repo.ClearByeWinner(m.Id, st);
    }

    // Шаг Б: продвинуть стартовые bye 1-го раунда WB (победитель есть, winner_participant ещё не проставлен).
    foreach (var m in _repo.GetMatches(tournamentId)
        .Where(x => roundInfo.TryGetValue(x.RoundId, out var i) && i.Bracket == BracketKind.Winners && i.RoundNumber == 1
                 && x.State == MatchState.Bye && x.WinnerParticipantId == null && x.PlayerAId != null)
        .ToList())
    {
        _repo.SetByeWinner(m.Id, m.PlayerAId.Value);
        AdvanceWinner(_repo.GetMatch(m.Id));
    }

    // Шаг В: каскад авто-bye в Losers/Final. За один проход — одно продвижение, затем полный пересчёт
    // (монотонность состояний гарантирует завершение).
    bool changed;
    do
    {
        changed = false;
        var all = _repo.GetMatches(tournamentId);
        var candidate = all
            .Where(x => roundInfo.TryGetValue(x.RoundId, out var i) && i.Bracket is BracketKind.Losers or BracketKind.Final)
            .Where(x => x.State is MatchState.Pending or MatchState.Scheduled)
            .Where(x => CountPlayers(x) == 1)
            .Where(x => all.Where(f => f.WinnerToMatchId == x.Id || f.LoserToMatchId == x.Id)
                            .All(f => f.State is MatchState.Finished or MatchState.Bye))   // все поставщики разрешены
            .OrderBy(x => roundInfo[x.RoundId])
            .FirstOrDefault();
        if (candidate is null) break;

        int winner = candidate.PlayerAId ?? candidate.PlayerBId ?? throw new ValidationException("Некорректный матч сетки.");
        _repo.SetByeWinner(candidate.Id, winner);
        AdvanceWinner(_repo.GetMatch(candidate.Id));
        changed = true;
    } while (changed);
}

private static int CountPlayers(Match m) => (m.PlayerAId != null ? 1 : 0) + (m.PlayerBId != null ? 1 : 0);

    // ---------- ROUND ROBIN: корректный circle method (все пары, без потерь) ----------
    private void BuildRoundRobin(int tournamentId)
    {
        var participants = _repo.GetParticipants(tournamentId);
        if (participants.Count < 2) return;
        var ids = participants.Select(p => p.Id).ToList();
        if (ids.Count % 2 == 1) ids.Add(-1);               // фиктивный оппонент = отдых в туре
        int m = ids.Count;
        var arr = ids.ToList();

        for (int r = 0; r < m - 1; r++)
        {
            var round = _repo.AddRound(tournamentId, BracketKind.Winners, r + 1, $"Тур {r + 1}");
            for (int i = 0; i < m / 2; i++)
            {
                int a = arr[i], b = arr[m - 1 - i];
                if (a == -1 || b == -1) continue;          // тур-пропуск не создаём матчем
                _repo.AddMatch(tournamentId, round.Id, a, b, MatchState.Scheduled, slotIndex: i + 1, groupRound: r + 1);
            }
            // фиксируем arr[0], остальное — циклический сдвиг вправо
            var rest = arr.GetRange(1, arr.Count - 1);
            rest.Insert(0, rest[^1]);
            rest.RemoveAt(rest.Count - 1);
            arr = new List<int> { arr[0] };
            arr.AddRange(rest);
        }
    }

    // ---------- SINGLE ELIMINATION ----------
    private void BuildSingleElimination(int tournamentId)
    {
        var active = GetActive(tournamentId);
        if (active.Count < 2) return;
        int size = NextPowerOfTwo(active.Count);
        int realPairs = active.Count - size / 2;
        int byes = size / 2 - realPairs;
        var byeWinners = ChooseByeParticipants(active, byes);
        var playing = Seed(active.Where(p => !byeWinners.Contains(p)).ToList());

        var round = _repo.AddRound(tournamentId, BracketKind.Winners, 1, Constants.BracketName(BracketKind.Winners, 1));
        var slots = new List<Match>();
        for (int i = 0; i < realPairs; i++)
            slots.Add(_repo.AddMatch(tournamentId, round.Id, playing[2 * i].Id, playing[2 * i + 1].Id, MatchState.Scheduled, slotIndex: i + 1));
        for (int i = 0; i < byeWinners.Count; i++)
            slots.Add(_repo.AddMatch(tournamentId, round.Id, byeWinners[i].Id, null, MatchState.Bye, slotIndex: realPairs + i + 1));

        BuildWinnerChain(tournamentId, slots, 1);
    }

    // ---------- DOUBLE ELIMINATION ----------
    private void BuildDoubleElimination(int tournamentId)
    {
        var active = GetActive(tournamentId);
        if (active.Count < 2) return;
        int size = NextPowerOfTwo(active.Count);
        int k = Log2(size);                                // число раундов WB
        int realPairs = active.Count - size / 2;
        int byes = size / 2 - realPairs;
        var byeWinners = ChooseByeParticipants(active, byes);
        var playing = Seed(active.Where(p => !byeWinners.Contains(p)).ToList());

        // 1. WB
        var wb1 = _repo.AddRound(tournamentId, BracketKind.Winners, 1, Constants.BracketName(BracketKind.Winners, 1));
        var wbSlots = new List<Match>();
        for (int i = 0; i < realPairs; i++)
            wbSlots.Add(_repo.AddMatch(tournamentId, wb1.Id, playing[2 * i].Id, playing[2 * i + 1].Id, MatchState.Scheduled, slotIndex: i + 1));
        for (int i = 0; i < byeWinners.Count; i++)
            wbSlots.Add(_repo.AddMatch(tournamentId, wb1.Id, byeWinners[i].Id, null, MatchState.Bye, slotIndex: realPairs + i + 1));
        var wbLevels = new List<List<Match>> { wbSlots };
        var prev = wbSlots; int rn = 1;
        while (prev.Count > 1)
        {
            rn++;
            var nr = _repo.AddRound(tournamentId, BracketKind.Winners, rn, Constants.BracketName(BracketKind.Winners, rn));
            var next = new List<Match>();
            for (int i = 0; i < prev.Count / 2; i++)
            {
                var m = _repo.AddMatch(tournamentId, nr.Id, null, null, MatchState.Pending, slotIndex: i + 1);
                _repo.SetWinnerTarget(prev[2 * i].Id, m.Id);
                _repo.SetWinnerTarget(prev[2 * i + 1].Id, m.Id);
                next.Add(m);
            }
            wbLevels.Add(next); prev = next;
        }

        // 2. LB: 2k-2 раундов; нечётные — внутренние, чётные — дропауты WB
        var lbLevels = new List<List<Match>>();
        if (k >= 2)
        {
            int lbCount = 2 * k - 2;
            for (int j = 1; j <= lbCount; j++)
            {
                int exp = (j % 2 == 1) ? (j + 3) / 2 : j / 2 + 1;
                int cnt = Math.Max(1, size >> exp);
                var lr = _repo.AddRound(tournamentId, BracketKind.Losers, j, Constants.BracketName(BracketKind.Losers, j));
                var lvl = new List<Match>();
                for (int i = 0; i < cnt; i++)
                    lvl.Add(_repo.AddMatch(tournamentId, lr.Id, null, null, MatchState.Pending, slotIndex: i + 1));
                lbLevels.Add(lvl);
            }
            // связи LB
            for (int j = 1; j <= lbCount; j++)
            {
                var cur = lbLevels[j - 1];
                if (j == 1)                                 // дропауты WB1 играют между собой
                {
                    var wb1m = wbLevels[0];
                    for (int i = 0; i < cur.Count; i++)
                    {
                        if (2 * i < wb1m.Count) _repo.SetLoserTarget(wb1m[2 * i].Id, cur[i].Id);
                        if (2 * i + 1 < wb1m.Count) _repo.SetLoserTarget(wb1m[2 * i + 1].Id, cur[i].Id);
                    }
                }
                else if (j % 2 == 1)                        // внутренний: победители prev LB по парам
                {
                    var pv = lbLevels[j - 2];
                    for (int i = 0; i < cur.Count; i++)
                    {
                        if (2 * i < pv.Count) _repo.SetWinnerTarget(pv[2 * i].Id, cur[i].Id);
                        if (2 * i + 1 < pv.Count) _repo.SetWinnerTarget(pv[2 * i + 1].Id, cur[i].Id);
                    }
                }
                else                                        // дропаут: победитель prev LB + проигравший WB
                {
                    var pv = lbLevels[j - 2];
                    int wbIdx = j / 2 + 1;                  // 1-based номер раунда WB
                    var wbM = wbIdx <= wbLevels.Count ? wbLevels[wbIdx - 1] : new List<Match>();
                    for (int i = 0; i < cur.Count; i++)
                    {
                        if (i < pv.Count) _repo.SetWinnerTarget(pv[i].Id, cur[i].Id);
                        if (i < wbM.Count) _repo.SetLoserTarget(wbM[i].Id, cur[i].Id);
                    }
                }
            }
        }

        // 3. Гранд-финал
        var fr = _repo.AddRound(tournamentId, BracketKind.Final, 1, "Финал");
        var gf = _repo.AddMatch(tournamentId, fr.Id, null, null, MatchState.Pending, slotIndex: 1);
        _repo.SetWinnerTarget(wbLevels[^1][0].Id, gf.Id);
        if (lbLevels.Count > 0) _repo.SetWinnerTarget(lbLevels[^1][0].Id, gf.Id);
    }

    private void BuildWinnerChain(int tournamentId, List<Match> slots, int startRound)
    {
        var prev = slots; int rn = startRound;
        while (prev.Count > 1)
        {
            rn++;
            var nr = _repo.AddRound(tournamentId, BracketKind.Winners, rn, Constants.BracketName(BracketKind.Winners, rn));
            var next = new List<Match>();
            for (int i = 0; i < prev.Count / 2; i++)
            {
                var m = _repo.AddMatch(tournamentId, nr.Id, null, null, MatchState.Pending, slotIndex: i + 1);
                _repo.SetWinnerTarget(prev[2 * i].Id, m.Id);
                _repo.SetWinnerTarget(prev[2 * i + 1].Id, m.Id);
                next.Add(m);
            }
            prev = next;
        }
    }

    // ---------- авто-проход bye (пишем победителя, НЕ трогаем loser/state=Finished) ----------


    // ---------- продвижение / откат ----------
    public void AdvanceWinner(Match match)
    {
        if (match.WinnerParticipantId is null) return;
        var t = _repo.GetTournament(match.TournamentId);
        if (match.WinnerToMatchId is int wid) PlaceInSlot(match.WinnerParticipantId.Value, wid);

        if (match.LoserParticipantId is int lid)
        {
            if (t.Format == TournamentFormat.SingleElimination)
                _repo.SetParticipantEliminated(lid, true);
            else if (t.Format == TournamentFormat.DoubleElimination)
            {
                int losses = _repo.GetParticipant(lid).Losses + 1;
                _repo.SetParticipantLosses(lid, losses);
                if (losses >= 2) _repo.SetParticipantEliminated(lid, true);
                else if (match.LoserToMatchId is int lmid) PlaceInSlot(lid, lmid);   // <-- проигравший в LB
            }
        }
    }

    public void RemoveAdvance(Match match)
    {
        if (match.WinnerParticipantId is int w && match.WinnerToMatchId is int wid) UnplaceFromSlot(w, wid);
        var t = _repo.GetTournament(match.TournamentId);
        if (match.LoserParticipantId is int lid)
        {
            if (t.Format == TournamentFormat.SingleElimination)
                _repo.SetParticipantEliminated(lid, false);
            else if (t.Format == TournamentFormat.DoubleElimination)
            {
                if (match.LoserToMatchId is int lmid) UnplaceFromSlot(lid, lmid);
                int losses = Math.Max(0, _repo.GetParticipant(lid).Losses - 1);
                _repo.SetParticipantLosses(lid, losses);
                if (losses < 2) _repo.SetParticipantEliminated(lid, false);
            }
        }
    }

    private void PlaceInSlot(int participantId, int targetId)
    {
        var nm = _repo.GetMatch(targetId);
        if (nm.PlayerAId is null) _repo.SetMatchSlot(targetId, 'A', participantId);
        else if (nm.PlayerBId is null) _repo.SetMatchSlot(targetId, 'B', participantId);
        else return;
        var rf = _repo.GetMatch(targetId);
        if (rf.State == MatchState.Pending && rf.PlayerAId != null && rf.PlayerBId != null)
            _repo.UpdateMatchState(targetId, MatchState.Scheduled);
    }

    private void UnplaceFromSlot(int participantId, int targetId)
    {
        var nm = _repo.GetMatch(targetId);
        if (nm.PlayerAId == participantId) _repo.SetMatchSlot(targetId, 'A', null);
        else if (nm.PlayerBId == participantId) _repo.SetMatchSlot(targetId, 'B', null);
        else return;
        var rf = _repo.GetMatch(targetId);
        if (rf.State == MatchState.Scheduled && (rf.PlayerAId is null || rf.PlayerBId is null))
            _repo.UpdateMatchState(targetId, MatchState.Pending);
    }

    public List<Participant> ChooseByeParticipants(List<Participant> candidates, int count)
    {
        var result = new List<Participant>(); var remaining = candidates.ToList();
        for (int i = 0; i < count && remaining.Count > 0; i++)
        {
            int maxPts = remaining.Max(p => p.TournamentPoints);
            var topPts = remaining.Where(p => p.TournamentPoints == maxPts).ToList();
            int maxR = (int)topPts.Max(p => p.Rating);
            var topR = topPts.Where(p => (int)p.Rating == maxR).ToList();
            var chosen = topR[Rng.Next(topR.Count)];
            result.Add(chosen); remaining.Remove(chosen);
        }
        return result;
    }

    private static List<Participant> Seed(List<Participant> list)   // змейка: сильный к слабому
    {
        var s = new List<Participant>();
        for (int i = 0; i < list.Count / 2; i++) { s.Add(list[i]); s.Add(list[list.Count - 1 - i]); }
        return s;
    }
    private List<Participant> GetActive(int tid) =>
        _repo.GetParticipants(tid).Where(p => !p.IsEliminated)
             .OrderByDescending(p => p.Rating).ThenBy(p => p.Id).ToList();
    private static int NextPowerOfTwo(int n) { int p = 1; while (p < n) p *= 2; return p; }
    private static int Log2(int n) { int r = 0; while ((1 << r) < n) r++; return r; }
}