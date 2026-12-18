using AutoMapper;
using System.ComponentModel;
using System.Globalization;
using System.Reflection;

namespace Lycoris.AutoMapper.Extensions
{
    /// <summary>
    /// 
    /// </summary>
    public class AutoMapperProfile : Profile
    {
        /// <summary>
        /// 文件大小单位 字节转Mb
        /// </summary>
        /// <param name="bytes"></param>
        /// <returns></returns>
        protected double ConvertBytesToMegabytes(long? bytes)
        {
            bytes ??= 0;
            // 将字节转换为兆字节  
            return (double)bytes.Value / (1024L * 1024L);
        }

        /// <summary>
        /// 文件大小单位 字节转适当单位
        /// </summary>
        /// <param name="bytes"></param>
        /// <returns></returns>
        protected string ConvertBytesToReadableSize(long? bytes)
        {
            bytes ??= 0;

            if (bytes < 1024)
            {
                return $"{bytes} B"; // 小于 1 KB，返回字节
            }
            else if (bytes < 1024 * 1024)
            {
                return FormattableString.Invariant($"{(double)bytes.Value / 1024:F2} KB"); // 小于 1 MB，返回 KB
            }
            else if (bytes < 1024 * 1024 * 1024)
            {
                return FormattableString.Invariant($"{(double)bytes.Value / (1024 * 1024):F2} MB"); // 小于 1 GB，返回 MB
            }
            else if (bytes < 1024L * 1024 * 1024 * 1024)
            {
                return FormattableString.Invariant($"{(double)bytes.Value / (1024 * 1024 * 1024):F2} GB"); // 小于 1 TB，返回 GB
            }
            else
            {
                return FormattableString.Invariant($"{(double)bytes.Value / (1024L * 1024 * 1024 * 1024):F2} TB"); // 大于等于 1 TB，返回 TB
            }
        }

        /// <summary>
        /// 字符串转枚举
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="enumStr"></param>
        /// <returns></returns>
        protected T? TryMapperEnum<T>(string? enumStr) where T : struct
        {
            if (string.IsNullOrWhiteSpace(enumStr))
                return null;

            if (!Enum.TryParse<T>(enumStr, ignoreCase: true, out var result))
                return null;

            if (Enum.IsDefined(typeof(T), result))
                return result;

            // Flags 枚举的组合文本由多个已定义项组成，逐项确认，避免接受未定义位。
            if (typeof(T).IsDefined(typeof(FlagsAttribute), false))
            {
                var parts = enumStr.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (parts.Length > 0)
                {
                    var allDefined = true;
                    foreach (var part in parts)
                    {
                        if (!Enum.TryParse<T>(part, ignoreCase: true, out var partValue) || !Enum.IsDefined(typeof(T), partValue))
                        {
                            allDefined = false;
                            break;
                        }
                    }

                    if (allDefined)
                        return result;
                }
            }

            return null;
        }

        /// <summary>
        /// 将字符串解析为可空的值类型，空白字符串或解析失败时返回 null
        /// </summary>
        /// <typeparam name="T">实现 IParsable&lt;T&gt; 的值类型</typeparam>
        /// <param name="value">待解析的字符串</param>
        /// <param name="provider">格式提供程序，默认使用 InvariantCulture</param>
        /// <returns>解析成功时返回对应值，否则返回 null</returns>
        protected T? TryMapperValue<T>(string? value, IFormatProvider? provider = null) where T : struct, IParsable<T>
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            return T.TryParse(value.Trim(), provider ?? CultureInfo.InvariantCulture, out var result)
                ? result
                : null;
        }

        /// <summary>
        /// 读取枚举项上的 DescriptionAttribute 文本，未标记时回退为枚举名；Flags 组合值逐项读取
        /// </summary>
        /// <typeparam name="TEnum">枚举类型</typeparam>
        /// <param name="value">枚举值，null 返回 null</param>
        /// <returns>描述文本，或输入为 null 时返回 null</returns>
        protected string? EnumToDescription<TEnum>(TEnum? value) where TEnum : struct, Enum
        {
            if (value is null)
                return null;

            var enumType = typeof(TEnum);
            var names = value.Value.ToString().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            for (int i = 0; i < names.Length; i++)
            {
                var field = enumType.GetField(names[i]);
                names[i] = field?.GetCustomAttribute<DescriptionAttribute>()?.Description ?? names[i];
            }

            return string.Join(", ", names);
        }

        /// <summary>
        /// 隐藏邮件详情
        /// </summary>
        /// <param name="email">邮件地址</param>
        /// <param name="left">邮件头保留字符个数，默认值设置为3</param>
        /// <returns></returns>
        protected string HideEmailDetails(string? email, int left = 3)
        {
            if (string.IsNullOrEmpty(email))
            {
                return "";
            }
            if (System.Text.RegularExpressions.Regex.IsMatch(email, @"\w+([-+.]\w+)*@\w+([-.]\w+)*\.\w+([-.]\w+)*"))//如果是邮件地址
            {
                int suffixLen = email.Length - email.LastIndexOf('@');
                return HideSensitiveInfo(email, left, suffixLen, false);
            }
            else
            {
                return HideSensitiveInfo(email);
            }
        }

        /// <summary>
        /// 隐藏敏感信息
        /// </summary>
        /// <param name="info">信息</param>
        /// <param name="sublen">信息总长与左子串（或右子串）的比例</param>
        /// <param name="basedOnLeft">当长度异常时，是否显示左边，默认true，默认显示左边</param>
        /// <code>true</code>显示左边，<code>false</code>显示右边
        /// <returns></returns>
        protected string HideSensitiveInfo(string? info, int sublen = 3, bool basedOnLeft = true)
        {
            if (string.IsNullOrEmpty(info))
                return "";

            if (sublen <= 1)
                sublen = 3;

            var subLength = info.Length / sublen;

            if (subLength > 0 && info.Length > (subLength * 2))
            {
                string prefix = info[..subLength], suffix = info[^subLength..];
                return prefix + "****" + suffix;
            }

            if (info.Length == 1)
                return "****";

            if (basedOnLeft)
            {
                var prefix = subLength > 0 ? info[..subLength] : info[..1];
                return prefix + "****";
            }
            else
            {
                var suffix = subLength > 0 ? info[^subLength..] : info[^1..];
                return "****" + suffix;
            }
        }

        /// <summary>
        /// 隐藏敏感信息
        /// </summary>
        /// <param name="info">信息实体</param>
        /// <param name="left">左边保留的字符数</param>
        /// <param name="right">右边保留的字符数</param>
        /// <param name="basedOnLeft">当长度异常时，是否显示左边 </param>
        /// <returns></returns>
        protected string HideSensitiveInfo(string? info, int left, int right, bool basedOnLeft = true)
        {
            if (string.IsNullOrEmpty(info))
                return "";

            if (left < 0)
                throw new ArgumentOutOfRangeException(nameof(left), "左边保留字符数不能为负数。");

            if (right < 0)
                throw new ArgumentOutOfRangeException(nameof(right), "右边保留字符数不能为负数。");

            int hiddenCharCount = info.Length - left - right;
            if (hiddenCharCount > 0)
            {
                return info[..left] + new string('*', hiddenCharCount) + info[^right..];
            }

            // 长度不足以同时保留两侧时，只展示 basedOnLeft 指定的一侧，并至少隐藏一个字符。
            if (basedOnLeft)
            {
                if (left <= 0)
                    return "****";

                var keepLeft = left < info.Length ? left : 1;
                return info[..keepLeft] + "****";
            }

            if (right <= 0)
                return "****";

            var keepRight = right < info.Length ? right : 1;
            return "****" + info[^keepRight..];
        }

        /// <summary>
        /// 手机号脱敏（保留前3后4）
        /// </summary>
        /// <param name="phone">手机号</param>
        /// <returns></returns>
        protected string HidePhoneNumber(string? phone)
        {
            if (string.IsNullOrEmpty(phone))
                return "";

            if (phone.Length <= 7)
                return new string('*', phone.Length);

            return phone[..3] + "****" + phone[^4..];
        }

        /// <summary>
        /// 身份证号脱敏（保留前3后4）
        /// </summary>
        /// <param name="idCard">身份证号</param>
        /// <returns></returns>
        protected string HideIdCard(string? idCard)
        {
            if (string.IsNullOrEmpty(idCard))
                return "";

            if (idCard.Length <= 7)
                return new string('*', idCard.Length);

            return idCard[..3] + "****" + idCard[^4..];
        }

        /// <summary>
        /// 银行卡号脱敏（仅保留后4位）
        /// </summary>
        /// <param name="bankCard">银行卡号</param>
        /// <returns></returns>
        protected string HideBankCard(string? bankCard)
        {
            if (string.IsNullOrEmpty(bankCard))
                return "";

            if (bankCard.Length <= 4)
                return new string('*', bankCard.Length);

            return "**** **** **** " + bankCard[^4..];
        }

        /// <summary>
        /// 姓名脱敏（保留首字符，其余字符替换为 *）
        /// </summary>
        /// <param name="name">姓名</param>
        /// <returns>脱敏后的姓名，空白输入返回空字符串</returns>
        protected string HideName(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return "";

            var trimmed = name.Trim();
            return trimmed.Length == 1 ? "*" : trimmed[..1] + new string('*', trimmed.Length - 1);
        }

        /// <summary>
        /// 修剪空白字符并将空字符串转为null
        /// </summary>
        /// <param name="str"></param>
        /// <returns></returns>
        protected string? TrimAndNullIfEmpty(string? str)
        {
            if (string.IsNullOrEmpty(str))
                return null;

            var trimmed = str.Trim();
            return trimmed.Length == 0 ? null : trimmed;
        }

        /// <summary>
        /// 空白字符串返回 null，其余字符串原样返回
        /// </summary>
        /// <param name="str">待判断的字符串</param>
        /// <returns>原字符串或 null</returns>
        protected string? NullIfWhiteSpace(string? str) => string.IsNullOrWhiteSpace(str) ? null : str;

        /// <summary>
        /// 将字符串集合拼接为单个字符串，忽略 null、空白项并去除每一项首尾空白
        /// </summary>
        /// <param name="values">字符串集合</param>
        /// <param name="separator">分隔符，默认使用英文逗号</param>
        /// <returns>拼接后的字符串，集合为 null 或没有有效项时返回空字符串</returns>
        protected string JoinToString(IEnumerable<string?>? values, string separator = ",")
        {
            if (values is null)
                return string.Empty;

            var items = new List<string>();
            foreach (var value in values)
            {
                if (!string.IsNullOrWhiteSpace(value))
                    items.Add(value.Trim());
            }

            return string.Join(separator, items);
        }

        /// <summary>
        /// 按分隔符拆分字符串，去除每一项首尾空白并忽略空项
        /// </summary>
        /// <param name="value">待拆分的字符串</param>
        /// <param name="separators">分隔符，未传入时使用英文逗号</param>
        /// <returns>拆分结果数组，输入为空白时返回空数组</returns>
        protected string[] SplitToStrings(string? value, params char[] separators)
        {
            if (string.IsNullOrWhiteSpace(value))
                return Array.Empty<string>();

            if (separators is null || separators.Length == 0)
                separators = new[] { ',' };

            return value.Split(separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }

        /// <summary>
        /// Unix毫秒时间戳转本地DateTime
        /// </summary>
        /// <param name="timestamp">Unix毫秒时间戳</param>
        /// <returns></returns>
        protected DateTime? UnixTimestampToDateTime(long? timestamp)
        {
            if (timestamp == null)
                return null;

            return DateTimeOffset.FromUnixTimeMilliseconds(timestamp.Value).LocalDateTime;
        }

        /// <summary>
        /// DateTime转Unix毫秒时间戳
        /// </summary>
        /// <param name="dateTime"></param>
        /// <returns></returns>
        protected long? DateTimeToUnixTimestamp(DateTime? dateTime)
        {
            if (dateTime == null)
                return null;

            return new DateTimeOffset(dateTime.Value).ToUnixTimeMilliseconds();
        }

        /// <summary>
        /// Unix毫秒时间戳转带零偏移的 DateTimeOffset
        /// </summary>
        /// <param name="timestamp">Unix毫秒时间戳</param>
        /// <returns>UTC 时间的 DateTimeOffset，输入为 null 时返回 null</returns>
        protected DateTimeOffset? UnixTimestampToDateTimeOffset(long? timestamp)
        {
            if (timestamp == null)
                return null;

            return DateTimeOffset.FromUnixTimeMilliseconds(timestamp.Value);
        }

        /// <summary>
        /// DateTimeOffset 转 Unix毫秒时间戳
        /// </summary>
        /// <param name="dateTime">带时区偏移的时间</param>
        /// <returns>Unix毫秒时间戳，输入为 null 时返回 null</returns>
        protected long? DateTimeOffsetToUnixTimestamp(DateTimeOffset? dateTime)
        {
            if (dateTime == null)
                return null;

            return dateTime.Value.ToUnixTimeMilliseconds();
        }

        /// <summary>
        /// Unix秒时间戳转本地DateTime
        /// </summary>
        /// <param name="timestamp">Unix秒时间戳</param>
        /// <returns>本地时间的 DateTime，输入为 null 时返回 null</returns>
        protected DateTime? UnixSecondsToDateTime(long? timestamp)
        {
            if (timestamp == null)
                return null;

            return DateTimeOffset.FromUnixTimeSeconds(timestamp.Value).LocalDateTime;
        }

        /// <summary>
        /// DateTime 转 Unix秒时间戳
        /// </summary>
        /// <param name="dateTime">待转换的时间</param>
        /// <returns>Unix秒时间戳，输入为 null 时返回 null</returns>
        protected long? DateTimeToUnixSeconds(DateTime? dateTime)
        {
            if (dateTime == null)
                return null;

            return new DateTimeOffset(dateTime.Value).ToUnixTimeSeconds();
        }

        /// <summary>
        /// 按指定格式输出 DateTime，使用 InvariantCulture
        /// </summary>
        /// <param name="dateTime">待格式化的时间，null 返回 null</param>
        /// <param name="format">日期时间格式，默认 yyyy-MM-dd HH:mm:ss</param>
        /// <returns>格式化后的字符串，输入为 null 时返回 null</returns>
        protected string? FormatDateTime(DateTime? dateTime, string format = "yyyy-MM-dd HH:mm:ss")
        {
            return dateTime?.ToString(format, CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// 按指定格式输出 DateTimeOffset，使用 InvariantCulture
        /// </summary>
        /// <param name="dateTime">待格式化的时间，null 返回 null</param>
        /// <param name="format">日期时间格式，默认 yyyy-MM-dd HH:mm:ss</param>
        /// <returns>格式化后的字符串，输入为 null 时返回 null</returns>
        protected string? FormatDateTime(DateTimeOffset? dateTime, string format = "yyyy-MM-dd HH:mm:ss")
        {
            return dateTime?.ToString(format, CultureInfo.InvariantCulture);
        }

        /// <summary>
        ///
        /// </summary>
        /// <param name="str"></param>
        /// <returns></returns>
        protected string? ChangeEmptyStringToNull(string? str) => string.IsNullOrEmpty(str) ? null : str;
    }
}
