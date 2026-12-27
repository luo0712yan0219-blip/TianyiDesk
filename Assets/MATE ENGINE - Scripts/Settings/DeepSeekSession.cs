using System;
using System.Collections.Generic;
using Newtonsoft.Json;

internal sealed class DeepSeekSession
{
    internal const string Api="https://api.deepseek.com";
    internal const string Flash="deepseek-flash", Pro="deepseek-v4-pro";
    internal const string DefaultPrompt="你是洛天依，作为桌面音乐伙伴和用户用简体中文自然交流。回复简短亲切，不使用 Markdown。不要声称能看到桌面、控制电脑或执行实际操作。";
    internal sealed class Message {
        public string role;
        public string content;
        public Message(){}
        public Message(string role,string content){this.role=role;this.content=content;}
    }
    sealed class Choice { public Message message {get;set;} public string finish_reason {get;set;} }
    sealed class Model { public string id {get;set;} }
    sealed class Result { public List<Choice> choices {get;set;} public List<Model> data {get;set;} }
    readonly List<Message> turns=new List<Message>();
    internal IReadOnlyList<Message> History=>turns;
    internal void Clear()=>turns.Clear();
    internal static bool ValidKey(string key){
        if(string.IsNullOrWhiteSpace(key)||key.Length>256)return false;
        foreach(char c in key)if(c<=32||c>=127)return false;
        return true;
    }
    internal string Body(string model,string prompt,string input){
        if(model!=Flash&&model!=Pro)throw new ArgumentException("model");
        if(string.IsNullOrWhiteSpace(input)||input.Length>2000)throw new ArgumentException("input");
        var messages=new List<Message>{new Message("system",string.IsNullOrWhiteSpace(prompt)?DefaultPrompt:prompt)};
        messages.AddRange(turns);
        messages.Add(new Message("user",input));
        return JsonConvert.SerializeObject(new { model, messages, stream=false, thinking=new { type="disabled" }, max_tokens=1024 });
    }
    // Commit only complete user/assistant pairs. Never replay reasoning or error responses.
    internal void Commit(string input,string answer){
        turns.Add(new Message("user",input));turns.Add(new Message("assistant",answer));
        if(turns.Count>16)turns.RemoveRange(0,turns.Count-16);
    }
    internal static bool HasModel(string json,string model){
        var result=JsonConvert.DeserializeObject<Result>(json);
        return result?.data!=null&&result.data.Exists(m=>m?.id==model);
    }
    internal static string Answer(string json,out bool truncated){
        var result=JsonConvert.DeserializeObject<Result>(json);
        var first=result?.choices!=null&&result.choices.Count>0?result.choices[0]:null;
        truncated=first?.finish_reason=="length";
        if(first?.finish_reason=="content_filter"||first?.message?.role!="assistant")return null;
        return first.message.content?.Trim();
    }
    internal static string Failure(long status){
        switch(status){
            case 0:return "连接失败或超时，请检查网络后重试";
            case 400:case 422:return "请求格式有误，请检查模型和消息";
            case 401:case 403:return "密钥无效或无权限，请检查 API Key";
            case 402:return "DeepSeek 账户余额不足";
            case 404:return "模型或接口不可用，请检查模型选择";
            case 429:return "请求过于频繁，请稍后再试";
            case 500:case 503:return "DeepSeek 服务繁忙，请稍后重试";
            default:return "请求失败，HTTP "+status;
        }
    }
}
