using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using TournamentApp.Core;
using TournamentApp.ViewModels;

namespace TournamentApp.Core;

public sealed class BoardView
{
    public UIElement Root { get; set; } = new TextBlock();
    public Dictionary<int, Border> MatchBorders { get; } = new();
}

public static class TournamentBoardRenderer
{
    
    private static Brush B(string h){ var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(h)); b.Freeze(); return b; }
    private static readonly Brush BrHeader=B("#E3F2FD"), BrDiag=B("#ECEFF1"), BrWin=B("#E8F5E9"),
        BrPend=B("#F5F5F5"), BrBrd=B("#BBBBBB"), BrAcc=B("#0078D7"), BrChamp=B("#FFF8E1"),
        BrChampB=B("#C9A227"), BrLine=B("#888888"), BrTitle=B("#8A8A00"), BrGreen=B("#1B5E20"), BrRed=B("#B71C1C");

    public static BoardView Build(MainViewModel vm, Action<MatchRow> open)
    {
        var v = new BoardView();
        if (vm.SelectedTournament is null || vm.Participants.Count == 0)
        { v.Root = new TextBlock { Text="Добавьте участников — сетка появится здесь.", FontSize=14, Foreground=Brushes.Gray, Margin=new Thickness(12) }; return v; }
        v.Root = vm.IsRoundRobin ? BuildMatrix(vm, v, open) : BuildBrackets(vm, v, open);
        return v;
    }

    // ===================== МАТРИЦА (перспектива строкового участника) =====================
    private static UIElement BuildMatrix(MainViewModel vm, BoardView v, Action<MatchRow> open)
    {
        var rows = vm.Matches.ToDictionary(m => m.Id);
        var matches = vm.Repository.GetMatches(vm.SelectedTournament!.Id);
var plist = vm.Participants.OrderBy(p => p.Id).ToList();
var names = plist.Select(p => p.Name).ToList();
var ids = plist.Select(p => p.Id).ToList();
int n = ids.Count;

        var outer = new StackPanel { Margin = new Thickness(8) };
        outer.Children.Add(Txt("Матрица встреч (каждый с каждым)", 18, true, align: TextAlignment.Left));
        outer.Children.Add(Txt("Счёт в клетке показан с точки зрения участника строки: «свои : чужие». Красный = поражение, зелёный = победа.", 12, fg: Brushes.Gray, align: TextAlignment.Left));

        var g = new Grid { Margin = new Thickness(0,8,0,0), HorizontalAlignment = HorizontalAlignment.Left };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(180) });
        for (int j=0;j<n;j++) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
        g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(52) });
        for (int i=0;i<n;i++) g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(50) });

        g.Children.Add(Put(Frame(Txt("Участник ↓ / соперник →",11,true), BrHeader),0,0));
        for (int j=0;j<n;j++) g.Children.Add(Put(Frame(Txt(names[j],11,true), BrHeader), j+1,0, tip:names[j]));
        for (int i=0;i<n;i++) g.Children.Add(Put(Frame(Txt(names[i],11,true,align:TextAlignment.Left), BrHeader),0,i+1, tip:names[i]));

        for (int i=0;i<n;i++) for (int j=0;j<n;j++)
        {
            if (i==j){ g.Children.Add(Put(Frame(Txt("×",12,true,Brushes.Gray), BrDiag), j+1,i+1)); continue; }
            var m = matches.FirstOrDefault(x =>
                (x.PlayerAId==ids[i]&&x.PlayerBId==ids[j])||(x.PlayerAId==ids[j]&&x.PlayerBId==ids[i]));
            Border cell;
            if (m is null){ cell = Frame(Txt("",11), BrPend); }
            else if (m.State==MatchState.Finished)
            {
                var sp = (m.Score??":").Split(':');
                int sa = sp.Length==2 && int.TryParse(sp[0], out var x1)?x1:0;
                int sb = sp.Length==2 && int.TryParse(sp[1], out var x2)?x2:0;
                bool iIsA = m.PlayerAId==ids[i];
                int mine = iIsA?sa:sb, opp = iIsA?sb:sa;
                bool win = mine>opp;
                cell = Frame(Txt($"{mine} : {opp}",12,true, win?BrGreen:BrRed), win?BrWin:B("#FFEBEE"), BrAcc, 1.5);
                Wire(cell, rows, m.Id, open, $"{names[i]} — {names[j]}: {mine}:{opp} ({(win?"победа":"поражение")})");
            }
            else if (m.State==MatchState.Scheduled)
            {
                cell = Frame(Txt("ввести результат",11,false,Brushes.Gray), Brushes.White, BrAcc, 1.5);
                Wire(cell, rows, m.Id, open, $"{names[i]} — {names[j]}: результат не введён");
            }
            else cell = Frame(Txt("",11), BrPend);
            g.Children.Add(Put(cell, j+1, i+1));
        }
        outer.Children.Add(g);
        return outer;
    }
    private static void Wire(Border c, Dictionary<int,MatchRow> rows, int id, Action<MatchRow> open, string tip)
    { c.Cursor=Cursors.Hand; c.ToolTip=tip; c.MouseLeftButtonUp+=(_,_)=>open(rows[id]); rows.TryGetValue(id, out var r); if(r!=null) c.Tag=r; }

    // ===================== ELIMINATION (Canvas, T-коннекторы) =====================
    private static UIElement BuildBrackets(MainViewModel vm, BoardView v, Action<MatchRow> open)
    {
        var rows = vm.Matches.ToDictionary(m=>m.Id);
        int tid = vm.SelectedTournament!.Id;
        var rounds = vm.Repository.GetRounds(tid);
        var all = vm.Repository.GetMatches(tid);
        var outer = new StackPanel { Margin = new Thickness(8) };
        outer.Children.Add(Txt("Турнирная сетка",18,true,align:TextAlignment.Left));
        outer.Children.Add(Txt("Клик по карточке — ввод/исправление результата.",12,fg:Brushes.Gray,align:TextAlignment.Left));

        var kinds = new[]{BracketKind.Winners,BracketKind.Losers,BracketKind.Final}.Where(k=>rounds.Any(r=>r.Bracket==k)).ToList();
        for (int s=0;s<kinds.Count;s++)
        {
            var sr = rounds.Where(r=>r.Bracket==kinds[s]).OrderBy(r=>r.RoundNumber).ToList();
            string? head = kinds[s] switch
            {
                BracketKind.Losers => "Сетка проигравших (lower bracket)",
                BracketKind.Final => "Гранд-финал",
                _ => vm.SelectedTournament.Format==TournamentFormat.DoubleElimination ? "Сетка победителей (upper bracket)" : null
            };
            if (head!=null) outer.Children.Add(Txt(head,15,true,BrTitle,TextAlignment.Left));
            outer.Children.Add(BuildSectionCanvas(sr, all, rows, v, open, withChampion: s==kinds.Count-1));
        }
        return outer;
    }

    private const double MW=210, MH=58, GH=84, GV=26, HDR=28, PAD=12;

    private static UIElement BuildSectionCanvas(List<TournamentRound> sr, List<Match> all,
        Dictionary<int,MatchRow> rows, BoardView v, Action<MatchRow> open, bool withChampion)
    {
        var rm = sr.Select(r => all.Where(m=>m.RoundId==r.Id).OrderBy(m=>m.SlotIndex).ToList()).ToList();
        int R = rm.Count; if (R==0) return new TextBlock();

        // раскладка по строкам: round0 плотно с дырками (i*2), далее — центр фидеров
        var rowOf = new Dictionary<int,int>();
        var occ = Enumerable.Range(0,R).Select(_=>new HashSet<int>()).ToList();
        int maxRow=0;
        for (int r=0;r<R;r++)
        {
            int i=0;
            foreach (var m in rm[r])
            {
                var fr = all.Where(x=>(x.WinnerToMatchId==m.Id||x.LoserToMatchId==m.Id)&&rowOf.ContainsKey(x.Id)).Select(x=>rowOf[x.Id]).ToList();
                int desired = (r==0||fr.Count==0) ? 2*i : (fr.Min()+fr.Max())/2;
                int row=Math.Max(0,desired); while(!occ[r].Add(row)) row++;
                rowOf[m.Id]=row; if(row>maxRow) maxRow=row; i++;
            }
        }

        double W = PAD*2 + R*MW + (R-1)*GH + (withChampion?GH+MW:0);
        double H = PAD*2 + HDR + (maxRow+1)*(MH+GV);
        var canvas = new Canvas { Width=W, Height=H, Background=Brushes.Transparent };
        Func<int,double> X = r => PAD + r*(MW+GH);
        Func<int,double> Y = row => PAD + HDR + row*(MH+GV);

        for (int r=0;r<R;r++)
            canvas.Children.Add(Head(sr[r].Name, X(r), MW));
        if (withChampion) canvas.Children.Add(Head("Чемпион", X(R), MW));

        for (int r=0;r<R;r++) foreach (var m in rm[r])
        {
            double x=X(r), y=Y(rowOf[m.Id]);
            var card = MatchBorder(m, rows, v, open);
            Canvas.SetLeft(card,x); Canvas.SetTop(card,y); card.Width=MW; card.Height=MH;
            canvas.Children.Add(card);

            if (r>0)
            {
                var fd = all.Where(x2=>(x2.WinnerToMatchId==m.Id||x2.LoserToMatchId==m.Id)&&rowOf.ContainsKey(x2.Id)).ToList();
                if (fd.Count>0)
                {
                    double xc = X(r-1)+MW+GH/2;             // ось коннектора
                    double yt = y+MH/2;
                    foreach (var f in fd)
                    {
                        double yf = Y(rowOf[f.Id])+MH/2;
                        canvas.Children.Add(HLine(X(r-1)+MW, xc, yf));   // хвостик фидера ДО оси
                    }
                    double ymin = fd.Min(f=>Y(rowOf[f.Id]))+MH/2;
                    double ymax = fd.Max(f=>Y(rowOf[f.Id]))+MH/2;
                    canvas.Children.Add(VLine(xc, ymin, ymax));          // вертикаль по оси
                    canvas.Children.Add(HLine(xc, x, yt));               // к цели ОТ оси
                }
            }
        }

if (withChampion)
{
    var last = rm[R - 1].FirstOrDefault();
    double xch = X(R);                                  // левый край колонки чемпиона (без +GH)
    double ych = last != null ? Y(rowOf[last.Id]) : Y(0);
    string nm = last is { State: MatchState.Finished } ? last.WinnerName : "—";
    var box = Frame(new StackPanel { Children = { Txt("Чемпион", 10, true, Brushes.Gray), Txt(nm, 13, true) } },
        BrChamp, BrChampB, 2);
    Canvas.SetLeft(box, xch);
    Canvas.SetTop(box, ych);
    box.Width = MW;
    box.Height = MH;
    canvas.Children.Add(box);

    if (last != null)
    {

        double ymid = ych + MH / 2;
        canvas.Children.Add(HLine(X(R - 1) + MW, xch, ymid));
    }
}
        return canvas;
    }

    private static Border MatchBorder(Match m, Dictionary<int,MatchRow> rows, BoardView v, Action<MatchRow> open)
    {
        var sp = new StackPanel();
        string names = m.State switch
        {
            MatchState.Bye => $"{m.NameA} — bye (проход)",
            MatchState.Pending when m.NameA.Length==0&&m.NameB.Length==0 => "ожидание соперников",
            _ => $"{m.NameA} — {m.NameB}"
        };
        sp.Children.Add(Txt(names,12,true,align:TextAlignment.Left));
        string res = m.State switch
        {
            MatchState.Finished => $"победил: {m.WinnerName}" + (string.IsNullOrEmpty(m.Score)?"":$"  [{m.NameA} {m.Score} {m.NameB}]"),
            MatchState.Bye => "без игры",
            MatchState.Scheduled => "введите счёт",
            _ => ""
        };
        if (res.Length>0) sp.Children.Add(Txt(res,10,fg:Brushes.Gray,align:TextAlignment.Left));
        bool click = m.State is MatchState.Scheduled or MatchState.Finished;
        var b = new Border{
            Background = m.State==MatchState.Finished?BrWin:Brushes.White,
            BorderBrush = click?BrAcc:BrBrd, BorderThickness=new Thickness(click?1.5:1),
            CornerRadius=new CornerRadius(5), Padding=new Thickness(8,4,8,4), Child=sp,
            ToolTip=$"{m.RoundName}. {names}. {Res(m)}"
        };
        b.Tag=(b.BorderBrush,b.BorderThickness);
        if (click){ b.Cursor=Cursors.Hand; b.MouseLeftButtonUp+=(_,_)=>{ if(rows.TryGetValue(m.Id,out var r)) open(r); }; v.MatchBorders[m.Id]=b; }
        else if (m.State==MatchState.Pending) b.Opacity=0.75;
        return b;
    }

    // ---------- примитивы ----------
    private static Line HLine(double x1,double x2,double y)=>new Line{X1=x1,X2=x2,Y1=y,Y2=y,Stroke=BrLine,StrokeThickness=2};
    private static Line VLine(double x,double y1,double y2)=>new Line{X1=x,X2=x,Y1=y1,Y2=y2,Stroke=BrLine,StrokeThickness=2};
    private static TextBlock Head(string t, double x, double w)
{
    var tb = Txt(t, 11, true, BrTitle, TextAlignment.Left);
    tb.Width = w;
    Canvas.SetLeft(tb, x);
    Canvas.SetTop(tb, PAD);
    return tb;
}    private static TextBlock Txt(string t,double s=11,bool bold=false,Brush? fg=null,TextAlignment align=TextAlignment.Center)=>new(){
        Text=t,FontSize=s,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,Foreground=fg??Brushes.Black,
        TextAlignment=align,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center,
        HorizontalAlignment=align==TextAlignment.Left?HorizontalAlignment.Left:HorizontalAlignment.Center};
    private static Border Frame(UIElement c,Brush bg,Brush? bd=null,double th=1)=>new(){
        Background=bg,BorderBrush=bd??BrBrd,BorderThickness=new Thickness(th),CornerRadius=new CornerRadius(4),
        Margin=new Thickness(2),Padding=new Thickness(5),Child=c,Tag=(bd??BrBrd,new Thickness(th))};
    private static FrameworkElement Put(FrameworkElement el,int col,int row,int span=1,string? tip=null){
        Grid.SetColumn(el,col);Grid.SetRow(el,row);if(span>1)Grid.SetRowSpan(el,span);if(tip!=null)el.ToolTip=tip;return el;}
    private static string Res(Match m)=>m.State switch{
        MatchState.Finished=>$"Победил {m.WinnerName}; счёт {m.NameA} {m.Score} {m.NameB}",
        MatchState.Bye=>"Проход без игры",_=>"Результат не введён"};
}