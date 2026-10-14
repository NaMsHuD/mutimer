using MuTimer;
int checks=0;
void Check(bool condition,string label){if(!condition)throw new Exception(label);checks++;}
string Page(string rows,string header="<th>#</th><th>Character</th><th>Rating</th>")=>$"<html><h1>Lucky of the Day</h1><table><tr>{header}</tr>{rows}</table></html>";
string Rows="<tr><td>1</td><td><a>Alice</a></td><td>1,234</td></tr><tr><td>2.</td><td>Bob</td><td>1 000</td></tr><tr><td>3</td><td>Carol</td><td>999.5</td></tr>";
var result=LuckyRankingParser.Parse(Page(Rows));Check(result.Count==3&&result[0] is {name:"Alice",rating:1234}&&result[2].rating==999.5,"rank and score parsing");
bool Reject(string page){try{LuckyRankingParser.Parse(page);return false;}catch(InvalidDataException){return true;}}
Check(Reject("<h1>Sorry, you have been blocked</h1>"),"blocked website is not an empty board");
Check(Reject(Page(Rows.Replace("<td>3</td>","<td>4</td>"))),"incomplete Top 3 rejected");
Check(Reject(Page(Rows.Replace("Carol","Bob"))),"duplicate identities rejected");
Check(Reject(Page(Rows.Replace("1,234","934"))),"non-descending rating rejected");
Check(Reject(Page(Rows.Replace("1,234","1,2"))),"ambiguous rating format rejected");
Check(Reject(Page(Rows.Replace("Carol","&lt;script&gt;"))),"decoded hostile name rejected");
var reordered=LuckyRankingParser.Parse(Page("<tr><td>Alice</td><td>1</td><td>20</td></tr><tr><td>Bob</td><td>2</td><td>10</td></tr><tr><td>Carol</td><td>3</td><td>5</td></tr>","<th>Name</th><th>Rank</th><th>Score</th>"));Check(reordered[0].name=="Alice","columns follow headers");
Console.WriteLine($"PASS {checks} native ranking parser checks");
