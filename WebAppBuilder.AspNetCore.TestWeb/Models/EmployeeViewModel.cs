using WebAppBuilder.ComponentModel;
using WebAppBuilder.ComponentModel.Annotations;

namespace WebAppBuilder.AspNetCore.TestWeb.Models
{
    [Display(ResourceType = typeof(Resource), Name = nameof(Resource.Employee))]
    public class EmployeeViewModel : ViewModel<EmployeeOperations>
    {
        [Display(ResourceType = typeof(Resource), Name = nameof(Resource.Name))]
        public string? Name { get; set; }

        [Display(ResourceType = typeof(Resource), Name = nameof(Resource.Gender))]
        public Gender? Gender { get; set; }

        [Display(ResourceType = typeof(Resource), Name = nameof(Resource.DateOfBirth))]
        public DateOnly? DateOfBirth { get; set; }

        [Display(ResourceType = typeof(Resource), Name = nameof(Resource.ContractStartDateTime))]
        public DateTime? ContractStartDateTime { get; set; }

        [Display(ResourceType = typeof(Resource), Name = nameof(Resource.StartOfTheWorkday))]
        public TimeOnly? StartOfTheWorkday { get; set; }

        [Display(ResourceType = typeof(Resource), Name = nameof(Resource.DailyWorkingTime))]
        public TimeSpan? DailyWorkingTime { get; set; }

        [Display(ResourceType = typeof(Resource), Name = nameof(Resource.WorkingDaysPerWeek))]
        public uint? WorkingDaysPerWeek { get; set; }

        [Display(ResourceType = typeof(Resource), Name = nameof(Resource.Integer))]
        public int? Integer { get; set; }

        [Display(ResourceType = typeof(Resource), Name = nameof(Resource.Salary))]
        public float? Salary { get; set; }

        [Display(ResourceType = typeof(Resource), Name = nameof(Resource.Address))]
        public Address Address { get; set; } = new();

        [Display(ResourceType = typeof(Resource), Name = nameof(Resource.Comments))]
        [TextType(TextType.MultiLine)]
        public string? Comments { get; set; }
    }

    public class Address
    {
        [Display]
        public string? PostalCode { get; set; }

        [Display]
        public string? City { get; set; }

        [Display]
        public string? Street { get; set; }

        [Display]
        public string? HouseNumber { get; set; }
    }

    public enum Gender
    {
        [Display(ResourceType = typeof(Resource), Name = nameof(Resource.Female))]
        Female,

        [Display(ResourceType = typeof(Resource), Name = nameof(Resource.Male))]
        Male
    }

    public class EmployeeOperations : FormOperationContainer
    {
        [Display(ResourceType = typeof(Resource), Name = nameof(Resource.Save))]
        public SaveFormOperation? Save { get; }

        [Display(ResourceType = typeof(Resource), Name = nameof(Resource.Cancel))]
        public CancelFormOperation? Cancel { get; }
    }
}
