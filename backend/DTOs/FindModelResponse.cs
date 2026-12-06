namespace DemographCube.Api.DTOs
{
    public sealed record FindModelResponse
    {
        public List<EntitiesTypyes> EntityType { get; init; } = [];
        public bool Success { get; set; }

    }
}
