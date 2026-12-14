using DocumentPortal.Models.Institutions;
using DocumentPortal.ViewModels.Institutions;

namespace DocumentPortal.Services.Institutions
{
    public static class InstitutionMapping
    {
        public static void CopyTo(this InstitutionInput input, Institution target)
        {
            target.Name = input.Name;
            target.ShortName = input.ShortName;
            target.Code = input.Code;
            target.FiscalCode = input.FiscalCode;
            target.Address = input.Address;
            target.City = input.City;
            target.County = input.County;
            target.Email = input.Email;
            target.Phone = input.Phone;
            target.Website = input.Website;
        }

        public static void CopyTo(this InstitutionInput input, InstitutionRequest target)
        {
            target.Name = input.Name;
            target.ShortName = input.ShortName;
            target.Code = input.Code;
            target.FiscalCode = input.FiscalCode;
            target.Address = input.Address;
            target.City = input.City;
            target.County = input.County;
            target.Email = input.Email;
            target.Phone = input.Phone;
            target.Website = input.Website;
        }

        public static InstitutionInput ToInput(this Institution source) => new()
        {
            Name = source.Name,
            ShortName = source.ShortName,
            Code = source.Code,
            FiscalCode = source.FiscalCode,
            Address = source.Address,
            City = source.City,
            County = source.County,
            Email = source.Email,
            Phone = source.Phone,
            Website = source.Website
        };

        public static InstitutionInput ToInput(this InstitutionRequest source) => new()
        {
            Name = source.Name,
            ShortName = source.ShortName,
            Code = source.Code,
            FiscalCode = source.FiscalCode,
            Address = source.Address,
            City = source.City,
            County = source.County,
            Email = source.Email,
            Phone = source.Phone,
            Website = source.Website
        };

        public static Institution ToInstitution(this InstitutionRequest source)
        {
            var institution = new Institution();
            source.ToInput().CopyTo(institution);
            return institution;
        }
    }
}
