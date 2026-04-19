using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GenAI.Hub.AppServices.Attributes
{
    [AttributeUsage(AttributeTargets.Property)]
    public class SourceFieldAttribute : Attribute
    {
        public string FieldName { get; }
        public SourceFieldAttribute(string fieldName) => FieldName = fieldName;
    }
}
