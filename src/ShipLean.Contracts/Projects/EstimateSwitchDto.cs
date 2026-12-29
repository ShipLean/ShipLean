namespace ShipLean.Contracts.Projects;

// What switching a project to tokens would act on: TaggedTasks items have a well-formed ctx:<n>k tag, PointedItems have story points.
public sealed record EstimateSwitchDto(int TaggedTasks, int PointedItems);
