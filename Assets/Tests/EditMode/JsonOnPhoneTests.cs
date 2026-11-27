using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HeroHQ.Rules.Data;
using Newtonsoft.Json;
using NUnit.Framework;

namespace HeroHQ.Tests
{
    // P3-01 (03 Architecture 9): the phone build (IL2CPP) uses Newtonsoft's AOT build (Runtime/AOT/Newtonsoft.Json.dll),
    // which can't fill an IReadOnlyDictionary from a file: the game refused heroes.json and teams.json and stopped on a
    // blue screen. The editor and PC builds use the full Newtonsoft, which can, so no load test here notices. This test
    // reads the data classes instead: nothing the JSON fills may be typed IReadOnlyDictionary.
    public class JsonOnPhoneTests
    {
        [Test]
        public void NoJsonFilledMember_IsAReadOnlyDictionary()
        {
            const BindingFlags all = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var found = new List<string>();
            foreach (var type in typeof(HeroDef).Assembly.GetTypes().Where(t => t.Namespace == typeof(HeroDef).Namespace))
            {
                var members = type.GetProperties(all).Select(p => (MemberInfo)p).Concat(type.GetFields(all));
                foreach (var member in members.Where(m => m.GetCustomAttribute<JsonPropertyAttribute>() != null))
                {
                    var memberType = member is PropertyInfo p ? p.PropertyType : ((FieldInfo)member).FieldType;
                    if (memberType.IsGenericType && memberType.GetGenericTypeDefinition() == typeof(IReadOnlyDictionary<,>))
                        found.Add(type.Name + "." + member.Name);
                }
            }
            CollectionAssert.IsEmpty(found,
                "The phone's JSON reader can't fill these; give each a plain Dictionary for the file to fill.");
        }
    }
}
