using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

class ChatCheck
{
    static void Require(bool ok, string name)
    {
        if(!ok) throw new Exception("Failed: "+name);
    }
    static int Main()
    {
        var session=new DeepSeekSession();
        var input="你好 \"测试\"\n\\🌙<b>字</b>";
        var body=JObject.Parse(session.Body(DeepSeekSession.Flash,"",input));
        var messages=(JArray)body["messages"];
        Require((string)body["model"]=="deepseek-flash" && !(bool)body["stream"] &&
            (string)body["thinking"]["type"]=="disabled" && (int)body["max_tokens"]==1024, "request");
        Require(messages.Count==2 && (string)messages[0]["role"]=="system" &&
            (string)messages[0]["content"]==DeepSeekSession.DefaultPrompt &&
            (string)messages[1]["content"]==input && (string)messages[1]["role"]=="user", "escaping");
        Require(session.History.Count==0,"pending message");
        string answer=DeepSeekSession.Answer(@"{""choices"":[{""message"":{""role"":""assistant"",""content"":"" 好呀！ "",""reasoning_content"":""PRIVATE""},""finish_reason"":""length""}]}",out var cut);
        Require(answer=="好呀！" && cut,"reply");
        Require(DeepSeekSession.Answer(@"{""choices"":[]}",out cut)==null && !cut,"empty");
        Require(DeepSeekSession.Answer(@"{""choices"":[{""message"":{""role"":""assistant"",""content"":""x""},""finish_reason"":""content_filter""}]}",out cut)==null,"filter");
        try{DeepSeekSession.Answer("oops",out cut);return 2;}catch(JsonException){}
        for(int i=0;i<10;i++)session.Commit("问题"+i,answer);
        string follow=session.Body(DeepSeekSession.Pro,"角色",input);
        messages=(JArray)JObject.Parse(follow)["messages"];
        Require(messages.Count==18 && (string)messages[0]["content"]=="角色" &&
            (string)messages[1]["content"]=="问题2" && (string)messages[16]["content"]==answer &&
            !follow.Contains("PRIVATE") && !follow.Contains("Authorization"),"bounded history");
        session.Clear();
        Require(session.History.Count==0,"clear");
        string models=@"{""data"":[{""id"":""deepseek-v4-pro""}]}";
        Require(DeepSeekSession.HasModel(models,DeepSeekSession.Pro) &&
                !DeepSeekSession.HasModel(models,DeepSeekSession.Flash),"models");
        Require(!DeepSeekSession.ValidKey("abc\n123") && !DeepSeekSession.ValidKey("") &&
            !DeepSeekSession.ValidKey(new string('x',257)) && DeepSeekSession.ValidKey("test-only"),"key validation");
        Require(DeepSeekSession.Failure(401).Contains("密钥") && DeepSeekSession.Failure(402).Contains("余额") &&
            DeepSeekSession.Failure(429).Contains("频繁") && DeepSeekSession.Failure(0).Contains("超时"),"errors");
        Console.WriteLine("PASS DeepSeek request, Unicode, model discovery, reply, truncation, invalid responses, history, key validation and errors");
        return 0;
    }
}
