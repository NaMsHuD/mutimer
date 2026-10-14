using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace MuTimer;

public sealed record LuckyRankingRow(int rank,string name,double rating);
public static class LuckyRankingParser
{
    static readonly TimeSpan Timeout=TimeSpan.FromSeconds(1);
    static IEnumerable<Match> Matches(string text,string pattern)=>Regex.Matches(text,pattern,RegexOptions.IgnoreCase|RegexOptions.Singleline,Timeout).Cast<Match>();
    static string Text(string html)=>Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(html,"<[^>]+>"," ",RegexOptions.Singleline,Timeout)),@"\s+"," ").Trim();
    public static IReadOnlyList<LuckyRankingRow> Parse(string html)
    {
        if(html.Length>2*1024*1024)throw new InvalidDataException("Ranking response is too large.");
        if(!Regex.IsMatch(Text(html),@"lucky\s+of\s+the\s+day",RegexOptions.IgnoreCase,Timeout))throw new InvalidDataException("Lucky of the Day ranking was not found. Open the ranking source to check website access.");
        foreach(var table in Matches(html,@"<table\b[^>]*>(.*?)</table>"))
        {
            int name=-1,rating=-1,rank=0;var result=new List<LuckyRankingRow>();bool header=false;
            foreach(var row in Matches(table.Groups[1].Value,@"<tr\b[^>]*>(.*?)</tr>"))
            {
                var cells=Matches(row.Groups[1].Value,@"<t[dh]\b[^>]*>(.*?)</t[dh]>").Select(m=>Text(m.Groups[1].Value)).ToArray();
                if(!header)
                {
                    name=Array.FindIndex(cells,c=>Regex.IsMatch(c,@"^(character|name|nickname|player)$",RegexOptions.IgnoreCase,Timeout));
                    rating=Array.FindIndex(cells,c=>Regex.IsMatch(c,@"^(rating|score|points|lotteries|tickets|lottery tickets)$",RegexOptions.IgnoreCase,Timeout));
                    int foundRank=Array.FindIndex(cells,c=>Regex.IsMatch(c,@"^(#|№|rank|place|position)$",RegexOptions.IgnoreCase,Timeout));if(foundRank>=0)rank=foundRank;
                    header=name>=0&&rating>=0;continue;
                }
                if(cells.Length<=Math.Max(rank,Math.Max(name,rating)))continue;
                if(!int.TryParse(cells[rank].TrimEnd('.'),NumberStyles.None,CultureInfo.InvariantCulture,out int position)||position is <1 or >3)continue;
                string numeric=cells[rating].Replace(" ","").Replace("\u00a0","");
                if(!Regex.IsMatch(numeric,@"^(?:\d+|\d{1,3}(?:,\d{3})+)(?:\.\d{1,3})?$",RegexOptions.None,Timeout)||!double.TryParse(numeric,NumberStyles.AllowThousands|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out double points))throw new InvalidDataException("Ranking score format changed; previous values retained.");
                result.Add(new(position,cells[name],points));
            }
            if(result.Count==3){Validate(result);return result.OrderBy(x=>x.rank).ToArray();}
        }
        throw new InvalidDataException("The Top 3 table could not be read. Previous values retained.");
    }
    public static void Validate(IReadOnlyList<LuckyRankingRow> rows)
    {
        var sorted=rows.OrderBy(x=>x.rank).ToArray();
        if(sorted.Length!=3||sorted.Where((r,i)=>r.rank!=i+1||string.IsNullOrWhiteSpace(r.name)||r.name.Length>32||r.name.Any(c=>char.IsControl(c)||c is '<' or '>')||!double.IsFinite(r.rating)||r.rating<0||r.rating>9007199254740991||i>0&&sorted[i-1].rating<r.rating).Any()||sorted.Select(r=>r.name).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=3)throw new InvalidDataException("Invalid Top 3 ranking data.");
    }
}

public sealed class LuckyLeaderboardFeed : IDisposable
{
    public const string Source="https://bless.gs/en/index.php?page=ratings&type=&show=resilienceday&serv=server1";
    readonly HttpClient client=new(new HttpClientHandler{UseCookies=false,AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(20)};
    readonly CancellationTokenSource cancellation=new();
    DateTimeOffset next;bool busy;
    public LuckyLeaderboardFeed(){client.DefaultRequestHeaders.UserAgent.ParseAdd("MuTimer/0.13.8 (+public-ranking-reader)");}
    public async Task<object?> Refresh(bool force=false)
    {
        var now=DateTimeOffset.UtcNow;if(busy||now<next&&!force)return null;if(force&&now<next-TimeSpan.FromSeconds(90))return null;
        busy=true;next=now.AddMinutes(2);
        try
        {
            using var response=await client.GetAsync(Source,HttpCompletionOption.ResponseHeadersRead,cancellation.Token);
            if(!response.IsSuccessStatusCode)throw new InvalidDataException(response.StatusCode==HttpStatusCode.Forbidden?"Website access was blocked. Open the ranking source; previous readings are preserved.":$"Website returned HTTP {(int)response.StatusCode}. Previous readings are preserved.");
            if(response.Content.Headers.ContentLength>2*1024*1024)throw new InvalidDataException("Ranking response is too large.");
            using var stream=await response.Content.ReadAsStreamAsync(cancellation.Token);using var reader=new StreamReader(stream);var buffer=new char[2*1024*1024+1];int total=0,n;
            while(total<buffer.Length&&(n=await reader.ReadAsync(buffer.AsMemory(total),cancellation.Token))>0)total+=n;
            if(total>2*1024*1024)throw new InvalidDataException("Ranking response is too large.");
            var rows=LuckyRankingParser.Parse(new string(buffer,0,total));
            return new{type="luckyRanking",status="ready",rows,at=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),source=Source};
        }
        catch(Exception error)when(error is HttpRequestException or IOException or OperationCanceledException or InvalidDataException or RegexMatchTimeoutException){return new{type="luckyRanking",status="error",error=error.Message,checkedAt=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),source=Source};}
        finally{busy=false;}
    }
    public void Dispose(){cancellation.Cancel();client.Dispose();cancellation.Dispose();}
}
