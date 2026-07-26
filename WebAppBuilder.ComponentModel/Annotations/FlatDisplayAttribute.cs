using System.Runtime.CompilerServices;

namespace WebAppBuilder.ComponentModel.Annotations
{
    public class FlatDisplayAttribute : DisplayAttribute
    {
        public FlatDisplayAttribute([CallerLineNumber] int order = 0) : base(order) { }
    }

    public class FlatGroupDisplayAttribute : FlatDisplayAttribute
    {
        public FlatGroupDisplayAttribute([CallerLineNumber] int order = 0) : base(order) { }
    }
}
