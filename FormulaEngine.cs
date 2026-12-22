using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

// Local safe recursive-descent evaluator for Excel formulas (no code execution).
static class FormulaEngine {
 sealed class FormulaError : Exception {
  public readonly string Code;
  public FormulaError(string code):base(code){Code=code;}
 }
 enum Kind { End, Number, Str, Bool, Ident, Cell, Sheet, Plus, Minus, Star, Slash, Caret, Amp, Eq, Ne, Lt, Le, Gt, Ge, LParen, RParen, Comma, Colon, Bang }
 struct Token {
  public Kind Kind;
  public string Text;
 }
 sealed class Val {
  public object Data; // double, string, bool, or FormulaError
  public bool IsErr {get{return Data is FormulaError;}}
  public FormulaError Err {get{return (FormulaError)Data;}}
  public static Val Num(double d){
   if(double.IsNaN(d)||double.IsInfinity(d))return Error("#NUM!");
   return new Val{Data=d};
  }
  public static Val Str(string s){return new Val{Data=s??""};}
  public static Val Flag(bool b){return new Val{Data=b};}
  public static Val Error(string code){return new Val{Data=new FormulaError(code)};}
  public static Val Empty(){return new Val{Data=null};}
  public bool IsEmpty {get{return Data==null;}}
  public double AsNum(){
   if(IsErr)throw Err;
   if(Data==null)return 0;
   if(Data is double)return (double)Data;
   if(Data is bool)return (bool)Data?1:0;
   double d;
   if(double.TryParse(((string)Data).Trim(),NumberStyles.Float,CultureInfo.InvariantCulture,out d))return d;
   throw new FormulaError("#VALUE!");
  }
  public bool AsBool(){
   if(IsErr)throw Err;
   if(Data==null)return false;
   if(Data is bool)return (bool)Data;
   if(Data is double)return (double)Data!=0;
   string s=((string)Data).Trim();
   if(s.Equals("TRUE",StringComparison.OrdinalIgnoreCase))return true;
   if(s.Equals("FALSE",StringComparison.OrdinalIgnoreCase))return false;
   throw new FormulaError("#VALUE!");
  }
  public string AsText(){
   if(IsErr)throw Err;
   if(Data==null)return "";
   if(Data is bool)return (bool)Data?"TRUE":"FALSE";
   if(Data is double)return ((double)Data).ToString("G15",CultureInfo.InvariantCulture);
   return (string)Data;
  }
  public string Format(){
   if(IsErr)return Err.Code;
   return AsText();
  }
  public static int Compare(Val a,Val b){
   if(a.IsErr)throw a.Err;
   if(b.IsErr)throw b.Err;
   double x,y;
   bool aNum=TryNum(a,out x),bNum=TryNum(b,out y);
   if(aNum&&bNum)return x.CompareTo(y);
   if(a.Data is bool && b.Data is bool)return ((bool)a.Data).CompareTo((bool)b.Data);
   return string.Compare(a.AsText(),b.AsText(),StringComparison.OrdinalIgnoreCase);
  }
  static bool TryNum(Val v,out double d){
   d=0;
   if(v.Data==null)return true;
   if(v.Data is double){d=(double)v.Data;return true;}
   if(v.Data is string)return double.TryParse(((string)v.Data).Trim(),NumberStyles.Float,CultureInfo.InvariantCulture,out d);
   return false;
  }
 }
 public static int ColIndex(string col){
  int idx=0;
  foreach(char ch in col){
   if(ch=='$')continue;
   char u=char.ToUpperInvariant(ch);
   if(u<'A'||u>'Z')break;
   idx=idx*26+(u-'A'+1);
  }
  return idx-1;
 }
 public static string ColName(int idx){
  string s="";
  for(idx++;idx>0;idx=(idx-1)/26)s=(char)('A'+(idx-1)%26)+s;
  return s;
 }
 static readonly Regex CellAddr=new Regex(@"^\$?([A-Za-z]{1,3})\$?([1-9][0-9]{0,5})$",RegexOptions.CultureInvariant);
 public static bool ParseAddr(string raw,out int col,out int row){
  col=row=0;
  var m=CellAddr.Match(raw??"");
  if(!m.Success)return false;
  col=ColIndex(m.Groups[1].Value);
  row=int.Parse(m.Groups[2].Value,CultureInfo.InvariantCulture);
  return col>=0&&col<16384&&row>=1&&row<=1048576;
 }
 static string NormalizeKey(string raw){
  int c,r;return ParseAddr(raw,out c,out r)?ColName(c)+r:null;
 }
 static List<Token> Lex(string expr){
  var list=new List<Token>();
  int i=0,n=expr.Length;
  while(i<n){
   char c=expr[i];
   if(char.IsWhiteSpace(c)){i++;continue;}
   if(c=='"'){
    var sb=new System.Text.StringBuilder();i++;
    while(i<n){
     if(expr[i]=='"'){if(i+1<n&&expr[i+1]=='"'){sb.Append('"');i+=2;}else{i++;break;}}
     else sb.Append(expr[i++]);
    }
    list.Add(new Token{Kind=Kind.Str,Text=sb.ToString()});continue;
   }
   if(c=='\''){
    var sb=new System.Text.StringBuilder();i++;
    while(i<n){
     if(expr[i]=='\''){if(i+1<n&&expr[i+1]=='\''){sb.Append('\'');i+=2;}else{i++;break;}}
     else sb.Append(expr[i++]);
    }
    if(i<n&&expr[i]=='!'){i++;list.Add(new Token{Kind=Kind.Sheet,Text=sb.ToString()});continue;}
    throw new FormulaError("#NAME?");
   }
   if(char.IsDigit(c)||(c=='.'&&i+1<n&&char.IsDigit(expr[i+1]))){
    int start=i;
    while(i<n&&(char.IsDigit(expr[i])||expr[i]=='.'))i++;
    if(i<n&&(expr[i]=='e'||expr[i]=='E')){
     i++;if(i<n&&(expr[i]=='+'||expr[i]=='-'))i++;
     while(i<n&&char.IsDigit(expr[i]))i++;
    }
    list.Add(new Token{Kind=Kind.Number,Text=expr.Substring(start,i-start)});continue;
   }
   if(char.IsLetter(c)||c=='$'||c=='_'){
    int start=i;
    while(i<n&&(char.IsLetterOrDigit(expr[i])||expr[i]=='$'||expr[i]=='_'||expr[i]=='.'))i++;
    string word=expr.Substring(start,i-start);
    if(i<n&&expr[i]=='!'){i++;list.Add(new Token{Kind=Kind.Sheet,Text=word});continue;}
    if(word.Equals("TRUE",StringComparison.OrdinalIgnoreCase)||word.Equals("FALSE",StringComparison.OrdinalIgnoreCase))
     list.Add(new Token{Kind=Kind.Bool,Text=word.ToUpperInvariant()});
    else if(CellAddr.IsMatch(word))
     list.Add(new Token{Kind=Kind.Cell,Text=word});
    else
     list.Add(new Token{Kind=Kind.Ident,Text=word.ToUpperInvariant()});
    continue;
   }
   if(c=='<'&&i+1<n&&expr[i+1]=='>'){list.Add(new Token{Kind=Kind.Ne});i+=2;continue;}
   if(c=='<'&&i+1<n&&expr[i+1]=='='){list.Add(new Token{Kind=Kind.Le});i+=2;continue;}
   if(c=='>'&&i+1<n&&expr[i+1]=='='){list.Add(new Token{Kind=Kind.Ge});i+=2;continue;}
   Kind k;
   switch(c){
    case '+':k=Kind.Plus;break;case '-':k=Kind.Minus;break;case '*':k=Kind.Star;break;
    case '/':k=Kind.Slash;break;case '^':k=Kind.Caret;break;case '&':k=Kind.Amp;break;
    case '=':k=Kind.Eq;break;case '<':k=Kind.Lt;break;case '>':k=Kind.Gt;break;
    case '(':k=Kind.LParen;break;case ')':k=Kind.RParen;break;case ',':k=Kind.Comma;break;
    case ':':k=Kind.Colon;break;case '!':k=Kind.Bang;break;
    default:throw new FormulaError("#NAME?");
   }
   list.Add(new Token{Kind=k});i++;
  }
  list.Add(new Token{Kind=Kind.End});
  return list;
 }

 // Callback returns raw cell value (null if blank, string/double/bool) or throws FormulaError("#CYCLE!") if recursive.
 public static bool TryEvaluate(string formula,string defaultSheet,Func<string,string,object> readCell,out string formatted,out bool isNumeric){
  formatted=null;isNumeric=false;
  if(string.IsNullOrWhiteSpace(formula)||!formula.StartsWith("="))return false;
  if(formula.Length>2048){formatted="#VALUE!";return true;}
  try{
   var tokens=Lex(formula.Substring(1));
   var parser=new Parser(tokens,defaultSheet,readCell);
   var val=parser.ParseComparison();
   if(parser.Current.Kind!=Kind.End)throw new FormulaError("#NAME?");
   if(val.IsErr){formatted=val.Err.Code;return true;}
   isNumeric=val.Data is double||val.Data==null;
   formatted=val.Data==null?"0":val.AsText();
   return true;
  }catch(FormulaError ex){
   formatted=ex.Code;isNumeric=false;return true;
  }catch{
   formatted="#VALUE!";isNumeric=false;return true;
  }
 }

 sealed class Parser {
  readonly List<Token> tokens;
  readonly string defaultSheet;
  readonly Func<string,string,object> readCell;
  int pos,depth;
  public Parser(List<Token> t,string sheet,Func<string,string,object> reader){tokens=t;defaultSheet=sheet;readCell=reader;}
  public Token Current {get{return tokens[pos];}}
  Token Take(){return tokens[pos++];}
  bool Match(Kind k){if(Current.Kind==k){pos++;return true;}return false;}
  void Guard(){if(++depth>64)throw new FormulaError("#VALUE!");}

  Val ReadVal(string sheet,string addr){
   string key=NormalizeKey(addr);
   if(key==null)throw new FormulaError("#REF!");
   object raw=readCell(sheet??defaultSheet,key);
   if(raw==null)return Val.Empty();
   if(raw is Val)return (Val)raw;
   if(raw is double)return Val.Num((double)raw);
   if(raw is bool)return Val.Flag((bool)raw);
   string s=raw.ToString();
   if(s.StartsWith("#"))return Val.Error(s);
   if(s.Length==0)return Val.Empty();
   double d;
   if(double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out d))return Val.Num(d);
   if(s.Equals("TRUE",StringComparison.OrdinalIgnoreCase))return Val.Flag(true);
   if(s.Equals("FALSE",StringComparison.OrdinalIgnoreCase))return Val.Flag(false);
   return Val.Str(s);
  }

  sealed class RangeArg {
   public string Sheet;
   public int Left,Top,Right,Bottom;
   public Val Single;
   public bool IsRange {get{return Single==null;}}
   public int CellCount {get{return (Right-Left+1)*(Bottom-Top+1);}}
  }

  RangeArg ParseRangeOrExpr(){
   int save=pos;
   string sheet=defaultSheet;
   if(Current.Kind==Kind.Sheet){sheet=Current.Text;pos++;}
   if(Current.Kind==Kind.Cell){
    string first=Take().Text;
    if(Match(Kind.Colon)){
     if(Current.Kind==Kind.Cell){
      string second=Take().Text;
      int c1,r1,c2,r2;
      if(!ParseAddr(first,out c1,out r1)||!ParseAddr(second,out c2,out r2))throw new FormulaError("#REF!");
      int left=Math.Min(c1,c2),right=Math.Max(c1,c2),top=Math.Min(r1,r2),bottom=Math.Max(r1,r2);
      if((long)(right-left+1)*(bottom-top+1)>100000)throw new FormulaError("#NUM!");
      return new RangeArg{Sheet=sheet,Left=left,Top=top,Right=right,Bottom=bottom};
     }
    }
   }
   pos=save;
   return new RangeArg{Single=ParseComparison()};
  }

  IEnumerable<Val> Expand(RangeArg arg){
   if(!arg.IsRange){yield return arg.Single;yield break;}
   for(int r=arg.Top;r<=arg.Bottom;r++)
    for(int c=arg.Left;c<=arg.Right;c++)
     yield return ReadVal(arg.Sheet,ColName(c)+r);
  }

  public Val ParseComparison(){
   Guard();
   var left=ParseConcat();
   while(Current.Kind==Kind.Eq||Current.Kind==Kind.Ne||Current.Kind==Kind.Lt||Current.Kind==Kind.Le||Current.Kind==Kind.Gt||Current.Kind==Kind.Ge){
    var op=Take().Kind;
    var right=ParseConcat();
    if(left.IsErr)return left;
    if(right.IsErr)return right;
    int cmp=Val.Compare(left,right);
    bool res=op==Kind.Eq?cmp==0:op==Kind.Ne?cmp!=0:op==Kind.Lt?cmp<0:op==Kind.Le?cmp<=0:op==Kind.Gt?cmp>0:cmp>=0;
    left=Val.Flag(res);
   }
   depth--;return left;
  }

  Val ParseConcat(){
   var left=ParseAdd();
   while(Match(Kind.Amp)){
    var right=ParseAdd();
    if(left.IsErr)return left;
    if(right.IsErr)return right;
    left=Val.Str(left.AsText()+right.AsText());
   }
   return left;
  }

  Val ParseAdd(){
   var left=ParseMul();
   while(Current.Kind==Kind.Plus||Current.Kind==Kind.Minus){
    var op=Take().Kind;
    var right=ParseMul();
    if(left.IsErr)return left;
    if(right.IsErr)return right;
    left=Val.Num(op==Kind.Plus?left.AsNum()+right.AsNum():left.AsNum()-right.AsNum());
   }
   return left;
  }

  Val ParseMul(){
   var left=ParsePow();
   while(Current.Kind==Kind.Star||Current.Kind==Kind.Slash){
    var op=Take().Kind;
    var right=ParsePow();
    if(left.IsErr)return left;
    if(right.IsErr)return right;
    if(op==Kind.Slash){
     double d=right.AsNum();if(d==0)return Val.Error("#DIV/0!");
     left=Val.Num(left.AsNum()/d);
    }else left=Val.Num(left.AsNum()*right.AsNum());
   }
   return left;
  }

  Val ParsePow(){
   var left=ParseUnary();
   if(Match(Kind.Caret)){
    var right=ParsePow();
    if(left.IsErr)return left;
    if(right.IsErr)return right;
    return Val.Num(Math.Pow(left.AsNum(),right.AsNum()));
   }
   return left;
  }

  Val ParseUnary(){
   if(Match(Kind.Plus))return ParseUnary();
   if(Match(Kind.Minus)){var v=ParseUnary();return v.IsErr?v:Val.Num(-v.AsNum());}
   return ParsePrimary();
  }

  Val ParsePrimary(){
   if(Current.Kind==Kind.Number){
    double d;if(!double.TryParse(Take().Text,NumberStyles.Float,CultureInfo.InvariantCulture,out d))throw new FormulaError("#NUM!");
    return Val.Num(d);
   }
   if(Current.Kind==Kind.Str)return Val.Str(Take().Text);
   if(Current.Kind==Kind.Bool)return Val.Flag(Take().Text=="TRUE");
   if(Current.Kind==Kind.Sheet){
    string sheet=Take().Text;
    if(Current.Kind!=Kind.Cell)throw new FormulaError("#REF!");
    return ReadVal(sheet,Take().Text);
   }
   if(Current.Kind==Kind.Cell)return ReadVal(defaultSheet,Take().Text);
   if(Match(Kind.LParen)){
    var v=ParseComparison();
    if(!Match(Kind.RParen))throw new FormulaError("#NAME?");
    return v;
   }
   if(Current.Kind==Kind.Ident){
    string fn=Take().Text;
    if(!Match(Kind.LParen))throw new FormulaError("#NAME?");
    var args=new List<RangeArg>();
    if(Current.Kind!=Kind.RParen){
     do{args.Add(ParseRangeOrExpr());}while(Match(Kind.Comma));
    }
    if(!Match(Kind.RParen))throw new FormulaError("#NAME?");
    return Call(fn,args);
   }
   throw new FormulaError("#VALUE!");
  }

  static bool MatchesCriteria(Val cell,Val criteria){
   if(cell.IsErr)return false;
   if(criteria.Data is string){
    string c=(string)criteria.Data;
    string op=null;string rhs=c;
    foreach(string prefix in new[]{"<>","<=",">=","<",">","="}){
     if(c.StartsWith(prefix)){op=prefix;rhs=c.Substring(prefix.Length);break;}
    }
    if(op!=null){
     double n;
     Val target=double.TryParse(rhs,NumberStyles.Float,CultureInfo.InvariantCulture,out n)?Val.Num(n):Val.Str(rhs);
     int cmp=Val.Compare(cell,target);
     return op=="="?cmp==0:op=="<>"?cmp!=0:op=="<"?cmp<0:op=="<="?cmp<=0:op==">"?cmp>0:cmp>=0;
    }
   }
   return Val.Compare(cell,criteria)==0;
  }

  List<double> CollectNumbers(List<RangeArg> args){
   var nums=new List<double>();
   foreach(var a in args)foreach(var v in Expand(a)){
    if(v.IsErr)throw v.Err;
    if(v.Data is double)nums.Add((double)v.Data);
    else if(!a.IsRange && !v.IsEmpty)nums.Add(v.AsNum());
   }
   return nums;
  }

  Val Call(string fn,List<RangeArg> args){
   switch(fn){
    case "SUM":{var n=CollectNumbers(args);return Val.Num(n.Sum());}
    case "AVERAGE":{var n=CollectNumbers(args);if(n.Count==0)return Val.Error("#DIV/0!");return Val.Num(n.Average());}
    case "COUNT":{var n=CollectNumbers(args);return Val.Num(n.Count);}
    case "COUNTA":{int c=0;foreach(var a in args)foreach(var v in Expand(a))if(!v.IsEmpty)c++;return Val.Num(c);}
    case "MIN":{var n=CollectNumbers(args);return Val.Num(n.Count==0?0:n.Min());}
    case "MAX":{var n=CollectNumbers(args);return Val.Num(n.Count==0?0:n.Max());}
    case "MEDIAN":{var n=CollectNumbers(args);if(n.Count==0)return Val.Error("#NUM!");n.Sort();return Val.Num((n[(n.Count-1)/2]+n[n.Count/2])/2.0);}
    case "PRODUCT":{var n=CollectNumbers(args);return Val.Num(n.Count==0?0:n.Aggregate(1.0,(x,y)=>x*y));}
    case "SUMSQ":{var n=CollectNumbers(args);return Val.Num(n.Sum(x=>x*x));}
    case "ABS":if(args.Count!=1)return Val.Error("#VALUE!");return Val.Num(Math.Abs(args[0].Single.AsNum()));
    case "SQRT":{if(args.Count!=1)return Val.Error("#VALUE!");double x=args[0].Single.AsNum();return x<0?Val.Error("#NUM!"):Val.Num(Math.Sqrt(x));}
    case "ROUND":{if(args.Count<1||args.Count>2)return Val.Error("#VALUE!");double x=args[0].Single.AsNum();int d=args.Count==2?(int)Math.Round(args[1].Single.AsNum()):0;return Val.Num(Math.Round(x,Math.Max(0,Math.Min(15,d)),MidpointRounding.AwayFromZero));}
    case "LEN":if(args.Count!=1)return Val.Error("#VALUE!");return Val.Num(args[0].Single.AsText().Length);
    case "UPPER":if(args.Count!=1)return Val.Error("#VALUE!");return Val.Str(args[0].Single.AsText().ToUpperInvariant());
    case "LOWER":if(args.Count!=1)return Val.Error("#VALUE!");return Val.Str(args[0].Single.AsText().ToLowerInvariant());
    case "TRIM":if(args.Count!=1)return Val.Error("#VALUE!");return Val.Str(Regex.Replace(args[0].Single.AsText().Trim(),@"\s+"," "));
    case "CONCAT":case "CONCATENATE":{var sb=new System.Text.StringBuilder();foreach(var a in args)foreach(var v in Expand(a))sb.Append(v.AsText());return Val.Str(sb.ToString());}
    case "NOT":if(args.Count!=1)return Val.Error("#VALUE!");return Val.Flag(!args[0].Single.AsBool());
    case "AND":{foreach(var a in args)foreach(var v in Expand(a)){if(v.IsEmpty)continue;if(!v.AsBool())return Val.Flag(false);}return Val.Flag(true);}
    case "OR":{foreach(var a in args)foreach(var v in Expand(a)){if(v.IsEmpty)continue;if(v.AsBool())return Val.Flag(true);}return Val.Flag(false);}
    case "IF":{
     if(args.Count<2||args.Count>3)return Val.Error("#VALUE!");
     var cond=args[0].Single;if(cond.IsErr)return cond;
     if(cond.AsBool())return args[1].Single;
     return args.Count==3?args[2].Single:Val.Flag(false);
    }
    case "IFERROR":{
     if(args.Count!=2)return Val.Error("#VALUE!");
     return args[0].Single.IsErr?args[1].Single:args[0].Single;
    }
    case "COUNTIF":{
     if(args.Count!=2||!args[0].IsRange)return Val.Error("#VALUE!");
     Val crit=args[1].Single;int count=0;
     foreach(var v in Expand(args[0]))if(MatchesCriteria(v,crit))count++;
     return Val.Num(count);
    }
    case "SUMIF":{
     if(args.Count<2||args.Count>3||!args[0].IsRange)return Val.Error("#VALUE!");
     Val crit=args[1].Single;
     var cond=args[0];
     var sumRange=args.Count==3&&args[2].IsRange?args[2]:cond;
     if(sumRange.CellCount!=cond.CellCount)return Val.Error("#VALUE!");
     var cVals=Expand(cond).ToList();var sVals=Expand(sumRange).ToList();
     double total=0;
     for(int i=0;i<cVals.Count;i++){
      if(MatchesCriteria(cVals[i],crit)&&sVals[i].Data is double)total+=(double)sVals[i].Data;
     }
     return Val.Num(total);
    }
    case "VLOOKUP":{
     if(args.Count<3||args.Count>4||!args[1].IsRange)return Val.Error("#VALUE!");
     Val needle=args[0].Single;if(needle.IsErr)return needle;
     var table=args[1];int colIdx=(int)Math.Round(args[2].Single.AsNum());
     if(colIdx<1||colIdx>(table.Right-table.Left+1))return Val.Error("#REF!");
     bool exact=args.Count==4?!args[3].Single.AsBool():false;
     int matchRow=-1;
     for(int r=table.Top;r<=table.Bottom;r++){
      var k=ReadVal(table.Sheet,ColName(table.Left)+r);
      if(k.IsErr)continue;
      int cmp=Val.Compare(k,needle);
      if(cmp==0){matchRow=r;break;}
      if(!exact&&cmp<0)matchRow=r;
      if(!exact&&cmp>0)break;
     }
     if(matchRow<0)return Val.Error("#N/A");
     return ReadVal(table.Sheet,ColName(table.Left+colIdx-1)+matchRow);
    }
    case "XLOOKUP":{
     if(args.Count<3||args.Count>4||!args[1].IsRange||!args[2].IsRange)return Val.Error("#VALUE!");
     Val needle=args[0].Single;if(needle.IsErr)return needle;
     var lookup=Expand(args[1]).ToList();
     var ret=Expand(args[2]).ToList();
     if(lookup.Count!=ret.Count)return Val.Error("#VALUE!");
     for(int i=0;i<lookup.Count;i++){
      if(!lookup[i].IsErr&&Val.Compare(lookup[i],needle)==0)return ret[i];
     }
     return args.Count==4?args[3].Single:Val.Error("#N/A");
    }
    default:return Val.Error("#NAME?");
   }
  }
 }
}
