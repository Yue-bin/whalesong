using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace WhaleSong.Cache;

/// <summary>
/// 缓存索引的 JSON 序列化上下文（源生成）。
///
/// 为什么用源生成而不是反射式序列化：本项目计划做 AOT/裁剪，
/// 反射式 <c>JsonSerializer.Serialize(object)</c> 在裁剪后需要额外的根描述符，
/// 否则会把需要的元数据裁掉。源生成 parse 期就固定了元数据，天然 AOT 安全。
/// </summary>
[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(List<CacheEntry>))]
internal sealed partial class CacheJsonContext : JsonSerializerContext
{
}
