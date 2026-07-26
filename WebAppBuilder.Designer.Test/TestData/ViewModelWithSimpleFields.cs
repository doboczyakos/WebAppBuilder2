using WebAppBuilder.ComponentModel;
using WebAppBuilder.ComponentModel.Annotations;

namespace WebAppBuilder.Designer.Test.TestData
{
    [Display(ResourceType = typeof(Resource), Name = nameof(Resource.ViewModelWithSimpleFields_Title))]
    public class ViewModelWithSimpleFields : ViewModel
    {
        [Display(ResourceType = typeof(Resource), Name = nameof(Resource.ViewModelWithSimpleFields_Name))]
        public string? Name { get; set; }

        [Display]
        [TextType(TextType.Password)]
        public string? Password { get; set; }

        [Display(ResourceType = typeof(Resource), Name = nameof(Resource.ViewModelWithSimpleFields_Gender))]
        public Gender? Gender { get; set; }

        [Display(ResourceType = typeof(Resource), Name = nameof(Resource.ViewModelWithSimpleFields_GenderRadio))]
        [SelectType(SelectType.RadioButtons)]
        public Gender? GenderRadio { get; set; }

        [Display(ResourceType = typeof(Resource), Name = nameof(Resource.ViewModelWithSimpleFields_DateOfBirth))]
        public DateOnly? DateOfBirth { get; set; }

        [Display(ResourceType = typeof(Resource), Name = nameof(Resource.ViewModelWithSimpleFields_ContractStartDateTime))]
        public DateTime? ContractStartDateTime { get; set; }

        [Display(ResourceType = typeof(Resource), Name = nameof(Resource.ViewModelWithSimpleFields_StartOfTheWorkday))]
        public TimeOnly? StartOfTheWorkday { get; set; }

        [Display(ResourceType = typeof(Resource), Name = nameof(Resource.ViewModelWithSimpleFields_DailyWorkingTime))]
        public TimeSpan? DailyWorkingTime { get; set; }

        [Display(ResourceType = typeof(Resource), Name = nameof(Resource.ViewModelWithSimpleFields_WorkingDaysPerWeek))]
        public uint? WorkingDaysPerWeek { get; set; }

        [Display(ResourceType = typeof(Resource), Name = nameof(Resource.ViewModelWithSimpleFields_Integer))]
        public int? Integer { get; set; }

        [Display(ResourceType = typeof(Resource), Name = nameof(Resource.ViewModelWithSimpleFields_Salary))]
        public float? Salary { get; set; }

        [Display(ResourceType = typeof(Resource), Name = nameof(Resource.ViewModelWithSimpleFields_Comments))]
        [TextType(TextType.MultiLine)]
        public string? Comments { get; set; }
    }

    public enum Gender
    {
        [Display(ResourceType = typeof(Resource), Name = nameof(Resource.Gender_Female))]
        Female,

        [Display(ResourceType = typeof(Resource), Name = nameof(Resource.Gender_Male))]
        Male
    }
}
