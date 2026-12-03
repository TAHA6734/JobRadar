namespace JobRadar.Business.Eval;

public record Confusion(int TP, int FP, int FN, int TN)
{
    public int N => TP + FP + FN + TN;
    public double Precision => TP + FP == 0 ? 0 : (double)TP / (TP + FP);
    public double Recall => TP + FN == 0 ? 0 : (double)TP / (TP + FN);
    public double F1 => Precision + Recall == 0 ? 0 : 2 * Precision * Recall / (Precision + Recall);
    public double Accuracy => N == 0 ? 0 : (double)(TP + TN) / N;
}

public record CategoryReport(int N, double Accuracy, IReadOnlyDictionary<(string Actual, string Predicted), int> Matrix);

/// <summary>Pure metric math. Positive class = "new-grad friendly". Zero divisions give 0.</summary>
public static class EvalMetrics
{
    public static Confusion Binary(IEnumerable<(bool Actual, bool Predicted)> pairs)
    {
        int tp = 0, fp = 0, fn = 0, tn = 0;
        foreach (var (a, p) in pairs)
        {
            if (a && p) tp++; else if (!a && p) fp++; else if (a && !p) fn++; else tn++;
        }
        return new Confusion(tp, fp, fn, tn);
    }

    public static CategoryReport Category(IEnumerable<(string Actual, string Predicted)> pairs)
    {
        var list = pairs.ToList();
        var matrix = list.GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count());
        var correct = list.Count(x => x.Actual == x.Predicted);
        return new CategoryReport(list.Count, list.Count == 0 ? 0 : (double)correct / list.Count, matrix);
    }
}
