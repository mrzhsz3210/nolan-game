using System.Text.Json;
using Nolan.Core.Winter.Office;

namespace Nolan.Persistence;

public sealed partial class WinterSaves
{
    private sealed record ExerciseRecord(string Edition, string Type, int Slot, string[] Actions);
    private static string ExerciseName(string type,int slot)=>type is "chancellor" or "mandate" && slot is 1 or 2?
        $"exercise-{type}-{slot}":throw new ArgumentOutOfRangeException(nameof(slot));
    public bool HasExercise(string type,int slot)=>Has(ExerciseName(type,slot));
    public void SaveExercise(string type,int slot,IEnumerable<string> actions)
    {
        string key=ExerciseName(type,slot);
        var item=new ExerciseRecord(_pack.Book.Edition,type,slot,actions.ToArray());
        Replay(item,type,slot);
        Atomic(key,JsonSerializer.SerializeToUtf8Bytes(item,Json));
    }

    public string[] LoadExercise(string type,int slot,bool backup=false)
    {
        var path=Resolve(ExerciseName(type,slot))+(backup?".bak":"");
        if(new FileInfo(path).Length>24000)throw new InvalidDataException("演练存档过大。");
        try
        {
            var item=JsonSerializer.Deserialize<ExerciseRecord>(File.ReadAllBytes(path),Json);
            if(item==null)throw new InvalidDataException("演练存档空缺。");
            Replay(item,type,slot);
            return item.Actions;
        }
        catch(Exception ex)when(ex is ArgumentException or JsonException or InvalidOperationException or KeyNotFoundException)
        {
            throw new InvalidDataException("无法按所存次序恢复演练。",ex);
        }
    }
    // 只接收当时合法的选择序列。读回用同一事件时钟重放，绝不把保存的余额和效果再相加。
    private void Replay(ExerciseRecord item,string type,int slot)
    {
        if(item.Edition!=_pack.Book.Edition || item.Type!=type || item.Slot!=slot || item.Actions==null ||
            item.Actions.Length>96 || item.Actions.Any(x=>string.IsNullOrWhiteSpace(x)||x.Length>52))
            throw new InvalidDataException("演练种类、版本或选择列表不符。");
        if(type=="chancellor")WinterOffice.Chancellor(item.Actions);
        else WinterOffice.Reform(item.Actions);
    }
}
