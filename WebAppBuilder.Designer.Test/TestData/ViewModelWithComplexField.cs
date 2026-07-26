using WebAppBuilder.ComponentModel;
using WebAppBuilder.ComponentModel.Annotations;

namespace WebAppBuilder.Designer.Test.TestData;

[Display(ResourceType = typeof(Resource), Name = nameof(Resource.ViewModelWithComplexField_Title))]
public class ViewModelWithComplexField : ViewModel
{
    [Display(ResourceType = typeof(Resource), Name = nameof(Resource.ViewModelWithComplexField_Address))]
    public Address Address { get; set; } = new();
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
