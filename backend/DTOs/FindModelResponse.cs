namespace DemographCube.Api.DTOs
{
    public sealed record FindModelResponse
    {
        public EntityTypes EntityType { get; init; }
        public bool Success { get; set; }

    }
}
