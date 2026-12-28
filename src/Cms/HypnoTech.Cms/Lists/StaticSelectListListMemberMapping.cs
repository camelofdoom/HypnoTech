using System.Collections.Generic;
using System.Reflection;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace HypnoTech.Cms.Lists
{
    public class StaticSelectListListMemberMapping : ListMemberMapping
    {
        public bool IsCheckbox { get; private set; }

        public StaticSelectListListMemberMapping AsCheckbox(string checkedValue, string uncheckedValue)
        {
            IsCheckbox = true;
            Values = [new("", uncheckedValue), new("", checkedValue)];
            return this;
        }

        public List<SelectListItem> Values { get; private set; }

        public StaticSelectListListMemberMapping(MemberInfo info, InputType type, string parentName) : base(info, type, parentName)
        {

        }

        public StaticSelectListListMemberMapping SetListOptions(List<SelectListItem> values)
        {
            IsCheckbox = false;
            Values = values;
            return this;
        }
    }
}
