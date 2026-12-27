using System;
using System.Reflection;

namespace HypnoTech.Cms.FormMemberImplementations
{
    public class GeneratedMemberMapping<TClass> : HiddenInputMapping
    {
        private readonly Func<TClass, object> _generator;

        public GeneratedMemberMapping(MemberInfo memberInfo, string accessPath, FormClassMapping classMapping, Func<TClass, object> generator) : base(memberInfo, accessPath, classMapping)
        {
            _generator = generator;

            InputType = InputType.Generated;
        }

        internal bool PreserveOnEdit { get; private set; }

        /// <summary>Generate on add or duplicate. Keep the stored value on ordinary edits.</summary>
        public GeneratedMemberMapping<TClass> GenerateOnce()
        {
            PreserveOnEdit = true;
            return this;
        }

        internal void Restore(TClass model, TClass stored)
        {
            var property = typeof(TClass).GetProperty(MemberName);
            property.SetValue(model, property.GetValue(stored));
        }

        public void Generate(TClass model)
        {
            model.GetType().GetProperty(MemberName)?.SetValue(model, _generator(model));
        }
    }
}
