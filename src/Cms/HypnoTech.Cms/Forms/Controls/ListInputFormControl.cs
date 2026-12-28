using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HypnoTech.Cms.FormMemberImplementations;
using HypnoTech.Cms.Lists;

namespace HypnoTech.Cms.Forms.Controls
{
    public class ListInputFormControl<TClass> : ListInputFormControl, IHasValue
    {
        public string ListName { get; }

        public List<TClass> Value { get; }

        object IHasValue.Value => Value;

        public bool HasValue => Value != null && Value.Any();

        public TClass ObjectTemplate => Activator.CreateInstance<TClass>();

        // The list editor posts every property in its JSON, including properties without controls.
        private bool Project => ((ListInputMapping<TClass>)Mapping).ProjectMappedMembers;

        public object EditorItems => Project ? Value?.Select(EditorItem) : Value;

        public object EditorTemplateItem => Project ? EditorItem(ObjectTemplate) : ObjectTemplate;

        private object EditorItem(TClass item) => MemberMappings.ToDictionary(member => member.MemberNameJs,
            member => ReadMember(member, item));

        private static object ReadMember(ListMemberMapping member, TClass item) =>
            member.MemberInfo is PropertyInfo property
                ? property.GetValue(item) : ((FieldInfo)member.MemberInfo).GetValue(item);

        public string ViewModelName => $"modelFor{Name}";

        public string Anchor => $"{Id}-anchor";

        public string Template => $"{Id}-template";

        public string NameColumnField { get; }

        public ICollection<ListMemberMapping> MemberMappings;

        public ICollection<ListMemberValidationInfo> Validation => MemberMappings.Select(p => new ListMemberValidationInfo(p)).ToList();

        public string SingularObjectName { get; set; }

        public bool Ordered { get; set; }

        public string OrderPropertyJs { get; set; }

        public string OrderProperty { get; set; }

        public ListInputFormControl(ListInputMapping<TClass> mapping) : base(mapping)
        {
            ListName = mapping.MemberName;
            NameColumnField = mapping.MemberMappings.FirstOrDefault(p => p.IsNameField)?.MemberNameJs;
            MemberMappings = mapping.MemberMappings;
            SingularObjectName = mapping.SingularObjectName;
            Ordered = mapping.Ordered;
            OrderProperty = mapping.OrderProperty;
            OrderPropertyJs = mapping.OrderPropertyJs;
        }

        public ListInputFormControl(ListInputMapping<TClass> mapping, object obj) : base(mapping)
        {
            Value = (List<TClass>)mapping.GetPropertyValue(obj);
            ListName = mapping.MemberName;
            NameColumnField = mapping.MemberMappings.FirstOrDefault(p => p.IsNameField)?.MemberNameJs;
            MemberMappings = mapping.MemberMappings;
            SingularObjectName = mapping.SingularObjectName;
            Ordered = mapping.Ordered;
            OrderProperty = mapping.OrderProperty;
            OrderPropertyJs = mapping.OrderPropertyJs;
        }

        internal override string ValidateMembers()
        {
            foreach (var member in MemberMappings.Where(m => m.CustomStringValidator != null))
            {
                foreach (var item in Value ?? [])
                {
                    var value = ReadMember(member, item);
                    var error = member.CustomStringValidator(value?.ToString());
                    if (!string.IsNullOrEmpty(error))
                    {
                        return error;
                    }
                }
            }
            return null;
        }

        public override string EditorTemplate => "ListInput";
    }

    public abstract class ListInputFormControl : FormControl
    {
        internal virtual string ValidateMembers() => null;

        protected ListInputFormControl(FormMemberMapping mapping) : base(mapping)
        {
        }
    }
}
