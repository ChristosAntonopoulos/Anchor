using AutoMapper;
using POS.Application.DTOs.Notes;
using POS.Core.Entities.Notes;

namespace POS.Application.Mappings;

public class NotesMappingProfile : Profile
{
    public NotesMappingProfile()
    {
        CreateMap<Note, NoteDto>();
        CreateMap<CreateNoteRequest, Note>()
            .ForMember(d => d.Id, o => o.Ignore())
            .ForMember(d => d.UserId, o => o.Ignore())
            .ForMember(d => d.CreatedAt, o => o.Ignore())
            .ForMember(d => d.UpdatedAt, o => o.Ignore())
            .ForMember(d => d.Tags, o => o.MapFrom(s => s.Tags ?? new List<string>()));
    }
}
