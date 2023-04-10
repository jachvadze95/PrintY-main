using AutoMapper;

namespace PrintY.PrinterManager.Infrastructure.Interfaces
{
    public interface IMapFrom<T>
    {
        void Mappings(Profile profile) => profile.CreateMap(typeof(T), GetType());
    }
}
