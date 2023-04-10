using AutoMapper;

namespace PrintY.PrinterManager.Infrastructure.MappingProfile
{
    public interface IMapFrom<T>
    {
        void Mappings(Profile profile) => profile.CreateMap(typeof(T), GetType());
    }
}
