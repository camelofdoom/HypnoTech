using System.Collections.Generic;
using System.Linq;
using HypnoTech.Cms.FormMemberImplementations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace HypnoTech.Cms.Forms.Controls
{
    public class StaticSelectListInputFormControl : FormControl, IHasValue
    {
        public string Value { get; }

        object IHasValue.Value => Value;

        public bool IsCheckbox => ((StaticSelectListInputMapping)Mapping).IsCheckbox;

        public bool HasValue => !string.IsNullOrEmpty(Value);

        public List<SelectListItem> Values { get; }

        public StaticSelectListInputFormControl(StaticSelectListInputMapping mapping) : base(mapping)
        {
            Values = CopyOptions(mapping);
            Values.First().Selected = true;
        }

        public StaticSelectListInputFormControl(StaticSelectListInputMapping mapping, object obj) : base(mapping)
        {
            Value = mapping.GetPropertyValue(obj)?.ToString();
            Values = CopyOptions(mapping);
            var selected = Values.FirstOrDefault(item => (item.Value ?? "") == (Value ?? ""));
            if (selected != null)
            {
                selected.Selected = true;
            }
        }

        // Mappings are shared across requests. Selection belongs to this form alone.
        private static List<SelectListItem> CopyOptions(StaticSelectListInputMapping mapping) =>
            mapping.Values.Select(item => new SelectListItem(item.Text, item.Value)
            {
                Disabled = item.Disabled,
                Group = item.Group
            }).ToList();

        public override string EditorTemplate => "StaticSelectListInput";
    }
}
