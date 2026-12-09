using System;
using System.Collections.Generic;
using DemographCube.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace DemographCube.Api.Data;

public partial class TrCubeContext : DbContext
{
    public TrCubeContext(DbContextOptions<TrCubeContext> options)
        : base(options)
    {
    }

    public virtual DbSet<CubeBirthDeathMonthly> CubeBirthDeathMonthly { get; set; }

    public virtual DbSet<CubeBirthdayDayOfYear> CubeBirthdayDayOfYear { get; set; }

    public virtual DbSet<CubeCityAgeSummary> CubeCityAgeSummary { get; set; }

    public virtual DbSet<CubeCityMigrationSummary> CubeCityMigrationSummary { get; set; }

    public virtual DbSet<CubeFertilityByYearCity> CubeFertilityByYearCity { get; set; }

    public virtual DbSet<CubeLifeExpectancy> CubeLifeExpectancy { get; set; }

    public virtual DbSet<CubeMigrationMatrix> CubeMigrationMatrix { get; set; }

    public virtual DbSet<CubeNameTrendsByYear> CubeNameTrendsByYear { get; set; }

    public virtual DbSet<CubeNameTrendsByYearCity> CubeNameTrendsByYearCity { get; set; }

    public virtual DbSet<CubeParentAgeByYear> CubeParentAgeByYear { get; set; }

    public virtual DbSet<DimCity> DimCity { get; set; }

    public virtual DbSet<DimDate> DimDate { get; set; }

    public virtual DbSet<FactPopulation> FactPopulation { get; set; }

    public virtual DbSet<VwCityAgeOverall> VwCityAgeOverall { get; set; }

    public virtual DbSet<VwLifeExpectancySummary> VwLifeExpectancySummary { get; set; }

    public virtual DbSet<VwPeakBirthDeathSeason> VwPeakBirthDeathSeason { get; set; }

    public virtual DbSet<VwTopNamesByYear> VwTopNamesByYear { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CubeBirthDeathMonthly>(entity =>
        {
            entity
                .HasNoKey()
                .ToTable("Cube_BirthDeathMonthly");

            entity.HasIndex(e => new { e.EventYear, e.EventMonth, e.Gender }, "CX_Cube_BirthDeathMonthly").IsClustered();

            entity.Property(e => e.Gender).HasMaxLength(20);
            entity.Property(e => e.MonthName).HasMaxLength(8);
            entity.Property(e => e.Season).HasMaxLength(9);
        });

        modelBuilder.Entity<CubeBirthdayDayOfYear>(entity =>
        {
            entity
                .HasNoKey()
                .ToTable("Cube_BirthdayDayOfYear");

            entity.HasIndex(e => new { e.BirthMonth, e.BirthDay }, "CX_Cube_BirthdayDayOfYear").IsClustered();

            entity.Property(e => e.MonthName).HasMaxLength(8);
        });

        modelBuilder.Entity<CubeCityAgeSummary>(entity =>
        {
            entity
                .HasNoKey()
                .ToTable("Cube_CityAgeSummary");

            entity.HasIndex(e => new { e.AddressCity, e.Gender }, "CX_Cube_CityAgeSummary").IsClustered();

            entity.Property(e => e.AddressCity).HasMaxLength(155);
            entity.Property(e => e.Age014).HasColumnName("Age0_14");
            entity.Property(e => e.Age1524).HasColumnName("Age15_24");
            entity.Property(e => e.Age2544).HasColumnName("Age25_44");
            entity.Property(e => e.Age4564).HasColumnName("Age45_64");
            entity.Property(e => e.AvgAgeYears).HasColumnType("decimal(6, 2)");
            entity.Property(e => e.Gender).HasMaxLength(20);
            entity.Property(e => e.SumAgeYears).HasColumnType("decimal(38, 2)");
        });

        modelBuilder.Entity<CubeCityMigrationSummary>(entity =>
        {
            entity
                .HasNoKey()
                .ToTable("Cube_CityMigrationSummary");

            entity.HasIndex(e => new { e.Scope, e.CityName }, "CX_Cube_CityMigrationSummary").IsClustered();

            entity.Property(e => e.CityName).HasMaxLength(155);
            entity.Property(e => e.OtherHomelandPct).HasColumnType("decimal(6, 2)");
            entity.Property(e => e.OwnHomelandPct).HasColumnType("decimal(6, 2)");
            entity.Property(e => e.Scope).HasMaxLength(5);
        });

        modelBuilder.Entity<CubeFertilityByYearCity>(entity =>
        {
            entity
                .HasNoKey()
                .ToTable("Cube_FertilityByYearCity");

            entity.HasIndex(e => new { e.YearType, e.CohortYear, e.CityName }, "CX_Cube_FertilityByYearCity").IsClustered();

            entity.Property(e => e.AvgChildrenPerMother).HasColumnType("decimal(6, 2)");
            entity.Property(e => e.CityName).HasMaxLength(155);
            entity.Property(e => e.YearType).HasMaxLength(20);
        });

        modelBuilder.Entity<CubeLifeExpectancy>(entity =>
        {
            entity
                .HasNoKey()
                .ToTable("Cube_LifeExpectancy");

            entity.HasIndex(e => new { e.DeathYear, e.HomelandCity, e.Gender }, "CX_Cube_LifeExpectancy").IsClustered();

            entity.Property(e => e.AvgLifespanYears).HasColumnType("decimal(6, 2)");
            entity.Property(e => e.Gender).HasMaxLength(20);
            entity.Property(e => e.HomelandCity).HasMaxLength(155);
        });

        modelBuilder.Entity<CubeMigrationMatrix>(entity =>
        {
            entity
                .HasNoKey()
                .ToTable("Cube_MigrationMatrix");

            entity.HasIndex(e => new { e.HomelandCity, e.AddressCity }, "CX_Cube_MigrationMatrix").IsClustered();

            entity.Property(e => e.AddressCity).HasMaxLength(155);
            entity.Property(e => e.HomelandCity).HasMaxLength(155);
        });

        modelBuilder.Entity<CubeNameTrendsByYear>(entity =>
        {
            entity
                .HasNoKey()
                .ToTable("Cube_NameTrendsByYear");

            entity.Property(e => e.FirstName).HasMaxLength(100);
            entity.Property(e => e.Gender).HasMaxLength(20);
        });

        modelBuilder.Entity<CubeNameTrendsByYearCity>(entity =>
        {
            entity
                .HasNoKey()
                .ToTable("Cube_NameTrendsByYearCity");

            entity.Property(e => e.CityType).HasMaxLength(15);
            entity.Property(e => e.CityName).HasMaxLength(155);
            entity.Property(e => e.FirstName).HasMaxLength(100);
            entity.Property(e => e.Gender).HasMaxLength(20);
        });

        modelBuilder.Entity<CubeParentAgeByYear>(entity =>
        {
            entity
                .HasNoKey()
                .ToTable("Cube_ParentAgeByYear");

            entity.HasIndex(e => e.BirthYear, "CX_Cube_ParentAgeByYear").IsClustered();

            entity.Property(e => e.AvgFatherAgeAtBirth).HasColumnType("decimal(5, 2)");
            entity.Property(e => e.AvgMotherAgeAtBirth).HasColumnType("decimal(5, 2)");
        });

        modelBuilder.Entity<DimCity>(entity =>
        {
            entity.HasKey(e => e.CityKey).HasName("PK__DimCity__D59D82F3082AD9EE");

            entity.ToTable("DimCity");

            entity.HasIndex(e => e.CityName, "UQ__DimCity__886159E57AC28894").IsUnique();

            entity.Property(e => e.CityName).HasMaxLength(155);
        });

        modelBuilder.Entity<DimDate>(entity =>
        {
            entity.HasKey(e => e.DateKey).HasName("PK__DimDate__40DF45E38D40C782");

            entity.ToTable("DimDate");

            entity.Property(e => e.DateKey).ValueGeneratedNever();
            entity.Property(e => e.MonthName).HasMaxLength(20);
            entity.Property(e => e.Season).HasMaxLength(15);
        });

        modelBuilder.Entity<FactPopulation>(entity =>
        {
            entity
                .HasNoKey()
                .ToTable("FactPopulation");

            entity.Property(e => e.CurrentAgeYears).HasColumnType("decimal(6, 2)");
            entity.Property(e => e.Gender).HasMaxLength(20);
            entity.Property(e => e.MartialStatus).HasMaxLength(30);
        });

        modelBuilder.Entity<VwCityAgeOverall>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("vw_CityAgeOverall");

            entity.Property(e => e.AddressCity).HasMaxLength(155);
            entity.Property(e => e.Age014).HasColumnName("Age0_14");
            entity.Property(e => e.Age1524).HasColumnName("Age15_24");
            entity.Property(e => e.Age2544).HasColumnName("Age25_44");
            entity.Property(e => e.Age4564).HasColumnName("Age45_64");
            entity.Property(e => e.AvgAgeYears).HasColumnType("decimal(6, 2)");
        });

        modelBuilder.Entity<VwLifeExpectancySummary>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("vw_LifeExpectancySummary");

            entity.Property(e => e.AvgLifespanYears).HasColumnType("decimal(6, 2)");
            entity.Property(e => e.Gender).HasMaxLength(20);
        });

        modelBuilder.Entity<VwPeakBirthDeathSeason>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("vw_PeakBirthDeathSeasons");

            entity.Property(e => e.MonthName).HasMaxLength(8);
            entity.Property(e => e.Season).HasMaxLength(9);
        });

        modelBuilder.Entity<VwTopNamesByYear>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("vw_TopNamesByYear");

            entity.Property(e => e.FirstName).HasMaxLength(100);
            entity.Property(e => e.Gender).HasMaxLength(20);
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
