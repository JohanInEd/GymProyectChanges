using GymSaaS.Application.Abstractions;
using GymSaaS.Domain.Common;
using GymSaaS.Domain.Entities;
using GymSaaS.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace GymSaaS.Infrastructure.Persistence;

public sealed class GymSaaSDbContext : DbContext
{
    private readonly ITenantProvider? _tenantProvider;

    public GymSaaSDbContext(DbContextOptions<GymSaaSDbContext> options, ITenantProvider? tenantProvider = null)
        : base(options)
    {
        _tenantProvider = tenantProvider;
    }

    public DbSet<Gym> Gyms => Set<Gym>();
    public DbSet<GymLogo> GymLogos => Set<GymLogo>();
    public DbSet<Plan> Plans => Set<Plan>();
    public DbSet<Member> Members => Set<Member>();
    public DbSet<Subscription> Subscriptions => Set<Subscription>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Attendance> Attendances => Set<Attendance>();
    public DbSet<InviteCode> InviteCodes => Set<InviteCode>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ClassTemplate> ClassTemplates => Set<ClassTemplate>();
    public DbSet<GymClass> GymClasses => Set<GymClass>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<ProgressRecord> ProgressRecords => Set<ProgressRecord>();
    public DbSet<ProgressGoal> ProgressGoals => Set<ProgressGoal>();
    public DbSet<ProgressNote> ProgressNotes => Set<ProgressNote>();
    public DbSet<Budget> Budgets => Set<Budget>();
    public DbSet<Equipment> Equipment => Set<Equipment>();
    public DbSet<Shift> Shifts => Set<Shift>();
    public DbSet<Exercise> Exercises => Set<Exercise>();
    public DbSet<ExerciseMedia> ExerciseMedia => Set<ExerciseMedia>();
    public DbSet<ExerciseMachine> ExerciseMachines => Set<ExerciseMachine>();
    public DbSet<Routine> Routines => Set<Routine>();
    public DbSet<RoutineExercise> RoutineExercises => Set<RoutineExercise>();
    public DbSet<WorkoutSet> WorkoutSets => Set<WorkoutSet>();
    public DbSet<MealPlan> MealPlans => Set<MealPlan>();
    public DbSet<MemberAssessment> MemberAssessments => Set<MemberAssessment>();
    public DbSet<MealLog> MealLogs => Set<MealLog>();
    public DbSet<UserToken> UserTokens => Set<UserToken>();
    public DbSet<SaasSubscription> SaasSubscriptions => Set<SaasSubscription>();
    public DbSet<SaasInvoice> SaasInvoices => Set<SaasInvoice>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Gym>(entity =>
        {
            entity.ToTable("Gyms");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Slug).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Email).HasMaxLength(254);
            entity.Property(x => x.Country).HasMaxLength(80);
            entity.Property(x => x.City).HasMaxLength(120);
            entity.Property(x => x.SubscriptionPlan).HasMaxLength(60);
            // varchar y no character(4): el tipo fijo de Postgres rellena con espacios y compara
            // ignorandolos, asi que "42" y "42  " serian el mismo valor. Todos los codigos miden
            // exactamente 4 (GymCodeRules lo garantiza), pero no hace falta un tipo con reglas de
            // comparacion propias para conseguirlo.
            entity.Property(x => x.Code).HasMaxLength(GymCodeRules.Length);
            entity.HasIndex(x => x.Slug).IsUnique();
            // Unico entre todos los gimnasios: es lo que resuelve a que tenant entra el cliente.
            // La columna es nullable y Postgres trata los NULL como distintos, asi que los
            // gimnasios anteriores a esta columna no chocan entre si.
            entity.HasIndex(x => x.Code).IsUnique();
        });

        modelBuilder.Entity<GymLogo>(entity =>
        {
            entity.ToTable("GymLogos");
            entity.HasKey(x => x.GymId);
            entity.Property(x => x.ContentType).HasMaxLength(40).IsRequired();
            entity.Property(x => x.ContentHash).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Bytes).IsRequired();
            entity.HasOne(x => x.Gym)
                .WithOne()
                .HasForeignKey<GymLogo>(x => x.GymId)
                .OnDelete(DeleteBehavior.Cascade);
            // Intentionally no HasQueryFilter (same reasoning as Gym): 1:1 with the tenant itself
            // and read anonymously by gym code before member login.
        });

        modelBuilder.Entity<Plan>(entity =>
        {
            entity.ToTable("Plans");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            entity.Property(x => x.Price).HasPrecision(18, 2);
            entity.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
            entity.HasOne(x => x.Gym)
                .WithMany(x => x.Plans)
                .HasForeignKey(x => x.TenantId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => _tenantProvider == null || x.TenantId == _tenantProvider.CurrentTenantId);
        });

        modelBuilder.Entity<Member>(entity =>
        {
            entity.ToTable("Members");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.FirstName).HasMaxLength(80).IsRequired();
            entity.Property(x => x.LastName).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Email).HasMaxLength(254);
            entity.Property(x => x.Phone).HasMaxLength(40);
            entity.Property(x => x.DocumentNumber).HasMaxLength(60);
            entity.Property(x => x.Gender).HasMaxLength(20);
            entity.Property(x => x.HeightCm).HasPrecision(6, 2);
            entity.Property(x => x.WeightKg).HasPrecision(6, 2);
            entity.Property(x => x.ChestCm).HasPrecision(6, 2);
            entity.Property(x => x.ArmCm).HasPrecision(6, 2);
            entity.Property(x => x.WaistCm).HasPrecision(6, 2);
            entity.Property(x => x.HipCm).HasPrecision(6, 2);
            entity.Property(x => x.LegCm).HasPrecision(6, 2);
            entity.HasIndex(x => new { x.TenantId, x.Email }).IsUnique();
            // Para listar "los clientes de este entrenador" sin recorrer la tabla entera.
            entity.HasIndex(x => new { x.TenantId, x.TrainerId });
            entity.HasOne(x => x.Gym)
                .WithMany(x => x.Members)
                .HasForeignKey(x => x.TenantId)
                .OnDelete(DeleteBehavior.Restrict);
            // El entrenador es un User, sin propiedad de navegacion: Users no tiene filtro por tenant
            // (el login resuelve el gimnasio desde el correo), asi que una navegacion desde aqui
            // saltaria ese filtro sin que se note. Que el entrenador sea de este gimnasio y tenga rol
            // Trainer lo comprueba el controlador. Restrict por el mismo motivo que User.MemberId:
            // los usuarios se desactivan, no se borran, y si alguna vez se borrara uno de verdad es
            // mejor que falle a que deje socios apuntando al vacio.
            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.TrainerId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => _tenantProvider == null || x.TenantId == _tenantProvider.CurrentTenantId);
        });

        modelBuilder.Entity<Subscription>(entity =>
        {
            entity.ToTable("Subscriptions");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.MemberId, x.Status });
            entity.HasOne(x => x.Member)
                .WithMany(x => x.Subscriptions)
                .HasForeignKey(x => x.MemberId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Plan)
                .WithMany(x => x.Subscriptions)
                .HasForeignKey(x => x.PlanId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => _tenantProvider == null || x.TenantId == _tenantProvider.CurrentTenantId);
        });

        modelBuilder.Entity<Payment>(entity =>
        {
            entity.ToTable("Payments");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            entity.Property(x => x.Provider).HasMaxLength(80);
            entity.Property(x => x.ProviderReference).HasMaxLength(160);
            entity.Property(x => x.VoidedBy).HasMaxLength(160);
            entity.HasIndex(x => new { x.TenantId, x.Status, x.PaidAt });
            entity.HasOne(x => x.Member)
                .WithMany(x => x.Payments)
                .HasForeignKey(x => x.MemberId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Subscription)
                .WithMany(x => x.Payments)
                .HasForeignKey(x => x.SubscriptionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => _tenantProvider == null || x.TenantId == _tenantProvider.CurrentTenantId);
        });

        modelBuilder.Entity<Attendance>(entity =>
        {
            entity.ToTable("Attendances");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Reason).HasMaxLength(160).IsRequired();
            entity.Property(x => x.RecordedByUserId).HasMaxLength(120);
            entity.Property(x => x.CheckedOutByUserId).HasMaxLength(120);
            entity.HasIndex(x => new { x.TenantId, x.CheckedInAt });
            entity.HasIndex(x => new { x.TenantId, x.MemberId, x.CheckedInAt });
            entity.HasIndex(x => new { x.TenantId, x.MemberId })
                .HasFilter("\"AccessGranted\" = true AND \"CheckedOutAt\" IS NULL")
                .IsUnique();
            entity.HasOne(x => x.Gym)
                .WithMany(x => x.Attendances)
                .HasForeignKey(x => x.TenantId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Member)
                .WithMany(x => x.Attendances)
                .HasForeignKey(x => x.MemberId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Subscription)
                .WithMany(x => x.Attendances)
                .HasForeignKey(x => x.SubscriptionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => _tenantProvider == null || x.TenantId == _tenantProvider.CurrentTenantId);
        });

        modelBuilder.Entity<InviteCode>(entity =>
        {
            entity.ToTable("InviteCodes");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Code).HasMaxLength(32).IsRequired();
            entity.HasIndex(x => x.Code).IsUnique();
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("Users");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Email).HasMaxLength(254).IsRequired();
            entity.Property(x => x.PasswordHash).HasMaxLength(400).IsRequired();
            entity.Property(x => x.FullName).HasMaxLength(160).IsRequired();
            entity.HasIndex(x => x.Email).IsUnique();
            entity.HasIndex(x => x.MemberId);
            entity.HasOne(x => x.Gym)
                .WithMany(x => x.Users)
                .HasForeignKey(x => x.TenantId)
                .OnDelete(DeleteBehavior.Restrict);
            // FK sin propiedad de navegacion (ver User.MemberId). Restrict porque los socios se
            // borran de forma logica (IsActive), nunca fisica: si alguna vez se borrara uno de
            // verdad, es mejor que falle a que deje una cuenta apuntando al vacio.
            entity.HasOne<Member>()
                .WithMany()
                .HasForeignKey(x => x.MemberId)
                .OnDelete(DeleteBehavior.Restrict);
            // Intentionally no HasQueryFilter: login must resolve the tenant from the
            // email lookup itself, before any tenant context exists (same reasoning as InviteCode).
        });

        modelBuilder.Entity<Expense>(entity =>
        {
            entity.ToTable("Expenses");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Category).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(400);
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            entity.Property(x => x.PaymentMethod).HasMaxLength(60);
            entity.Property(x => x.Provider).HasMaxLength(160);
            entity.Property(x => x.VoidedBy).HasMaxLength(160);
            entity.HasIndex(x => new { x.TenantId, x.ExpenseDate });
            entity.HasQueryFilter(x => _tenantProvider == null || x.TenantId == _tenantProvider.CurrentTenantId);
        });

        modelBuilder.Entity<Product>(entity =>
        {
            entity.ToTable("Products");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Sku).HasMaxLength(60).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Category).HasMaxLength(80);
            entity.Property(x => x.Price).HasPrecision(18, 2);
            entity.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            entity.HasIndex(x => new { x.TenantId, x.Sku }).IsUnique();
            entity.HasQueryFilter(x => _tenantProvider == null || x.TenantId == _tenantProvider.CurrentTenantId);
        });

        modelBuilder.Entity<ClassTemplate>(entity =>
        {
            entity.ToTable("ClassTemplates");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Coach).HasMaxLength(120);
            entity.Property(x => x.Room).HasMaxLength(120);
            entity.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
            entity.HasQueryFilter(x => _tenantProvider == null || x.TenantId == _tenantProvider.CurrentTenantId);
        });

        modelBuilder.Entity<GymClass>(entity =>
        {
            entity.ToTable("GymClasses");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Coach).HasMaxLength(120);
            entity.Property(x => x.Time).HasMaxLength(10).IsRequired();
            entity.Property(x => x.Room).HasMaxLength(120);
            entity.HasIndex(x => new { x.TenantId, x.Date });
            entity.HasQueryFilter(x => _tenantProvider == null || x.TenantId == _tenantProvider.CurrentTenantId);
        });

        modelBuilder.Entity<Reservation>(entity =>
        {
            entity.ToTable("Reservations");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Status).HasMaxLength(20).IsRequired();
            entity.HasIndex(x => new { x.TenantId, x.GymClassId, x.MemberId });
            // Un socio no puede tener dos reservas confirmadas en la misma clase. La comprobacion en
            // memoria de Reserve no basta con dos recepcionistas reservando a la vez.
            entity.HasIndex(x => new { x.GymClassId, x.MemberId })
                .HasFilter("\"Status\" = 'confirmed'")
                .IsUnique()
                .HasDatabaseName("IX_Reservations_GymClassId_MemberId_Confirmed");
            entity.HasOne(x => x.GymClass)
                .WithMany(x => x.Reservations)
                .HasForeignKey(x => x.GymClassId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.Member)
                .WithMany()
                .HasForeignKey(x => x.MemberId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => _tenantProvider == null || x.TenantId == _tenantProvider.CurrentTenantId);
        });

        modelBuilder.Entity<ProgressRecord>(entity =>
        {
            entity.ToTable("ProgressRecords");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.WeightKg).HasPrecision(6, 2);
            entity.Property(x => x.ChestCm).HasPrecision(6, 2);
            entity.Property(x => x.ArmCm).HasPrecision(6, 2);
            entity.Property(x => x.WaistCm).HasPrecision(6, 2);
            entity.Property(x => x.HipCm).HasPrecision(6, 2);
            entity.Property(x => x.LegCm).HasPrecision(6, 2);
            entity.Property(x => x.BodyFatPercentage).HasPrecision(5, 2);
            entity.Property(x => x.RecordedBy).HasMaxLength(160);
            entity.HasIndex(x => new { x.TenantId, x.MemberId, x.Date });
            entity.HasOne(x => x.Member)
                .WithMany()
                .HasForeignKey(x => x.MemberId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasQueryFilter(x => _tenantProvider == null || x.TenantId == _tenantProvider.CurrentTenantId);
        });

        modelBuilder.Entity<ProgressGoal>(entity =>
        {
            entity.ToTable("ProgressGoals");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Title).HasMaxLength(200).IsRequired();
            entity.Property(x => x.TargetValue).HasPrecision(12, 2);
            entity.Property(x => x.Unit).HasMaxLength(40);
            entity.HasIndex(x => new { x.TenantId, x.MemberId });
            entity.HasOne(x => x.Member)
                .WithMany()
                .HasForeignKey(x => x.MemberId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasQueryFilter(x => _tenantProvider == null || x.TenantId == _tenantProvider.CurrentTenantId);
        });

        modelBuilder.Entity<ProgressNote>(entity =>
        {
            entity.ToTable("ProgressNotes");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Text).HasMaxLength(2000).IsRequired();
            entity.Property(x => x.Author).HasMaxLength(160);
            entity.HasIndex(x => new { x.TenantId, x.MemberId });
            entity.HasOne(x => x.Member)
                .WithMany()
                .HasForeignKey(x => x.MemberId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasQueryFilter(x => _tenantProvider == null || x.TenantId == _tenantProvider.CurrentTenantId);
        });

        modelBuilder.Entity<Budget>(entity =>
        {
            entity.ToTable("Budgets");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Category).HasMaxLength(80).IsRequired();
            entity.Property(x => x.MonthlyLimit).HasPrecision(18, 2);
            entity.HasIndex(x => new { x.TenantId, x.Category }).IsUnique();
            entity.HasQueryFilter(x => _tenantProvider == null || x.TenantId == _tenantProvider.CurrentTenantId);
        });

        modelBuilder.Entity<Equipment>(entity =>
        {
            entity.ToTable("Equipment");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Category).HasMaxLength(80);
            entity.Property(x => x.Status).HasMaxLength(40).IsRequired();
            entity.Property(x => x.InternalCode).HasMaxLength(MachineRules.CodeMaxLength);
            entity.Property(x => x.Zone).HasMaxLength(80);
            entity.HasIndex(x => new { x.TenantId });
            // Unico dentro del gimnasio, no en la plataforma: dos gimnasios distintos pueden llamar
            // MAQ-014 a maquinas distintas. Filtrado a las filas con codigo para que los equipos
            // dados de alta antes de esta columna, que no tienen ninguno, no choquen entre si.
            entity.HasIndex(x => new { x.TenantId, x.InternalCode })
                .HasFilter("\"InternalCode\" IS NOT NULL")
                .IsUnique();
            entity.HasOne(x => x.Gym)
                .WithMany()
                .HasForeignKey(x => x.TenantId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => _tenantProvider == null || x.TenantId == _tenantProvider.CurrentTenantId);
        });

        modelBuilder.Entity<Shift>(entity =>
        {
            entity.ToTable("Shifts");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Employee).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Role).HasMaxLength(80);
            entity.Property(x => x.StartTime).HasMaxLength(10).IsRequired();
            entity.Property(x => x.EndTime).HasMaxLength(10).IsRequired();
            entity.Property(x => x.Commission).HasPrecision(18, 2);
            entity.HasIndex(x => new { x.TenantId, x.Date });
            entity.HasQueryFilter(x => _tenantProvider == null || x.TenantId == _tenantProvider.CurrentTenantId);
        });

        // ---- Dominio de entrenamiento: ejercicios y su multimedia -------------------------------
        // Los enums de estas tres tablas se guardan como texto y no como int, que es lo que hace el
        // resto del proyecto. El motivo es local: grupos_secundarios y contraindicaciones son
        // arreglos de Postgres con el mismo vocabulario que las columnas escalares de al lado, y
        // tener "Pierna" en una columna y 2 en la siguiente para decir lo mismo se lee peor que la
        // inconsistencia con las otras tablas. La conversion es explicita, asi que renombrar un
        // valor del enum es un cambio con migracion, no un cambio silencioso.
        modelBuilder.Entity<Exercise>(entity =>
        {
            entity.ToTable("Exercises");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
            entity.Property(x => x.PrimaryMuscleGroup).HasConversion<string>().HasMaxLength(30).IsRequired();
            entity.Property(x => x.Type).HasConversion<string>().HasMaxLength(20).IsRequired();
            entity.Property(x => x.MovementPattern).HasConversion<string>().HasMaxLength(30).IsRequired();
            entity.Property(x => x.MinimumLevel).HasConversion<string>().HasMaxLength(20).IsRequired();
            // Otro como valor por defecto en la base y no solo en la entidad: las filas que ya
            // existen se rellenan con el al aplicar la migracion, que es justo lo que significan —
            // nadie declaro categoria. Ningun ejercicio se retira ni cambia de sitio por esto.
            entity.Property(x => x.EquipmentCategory)
                .HasConversion<string>()
                .HasMaxLength(20)
                .HasDefaultValue(EquipmentCategory.Otro)
                .IsRequired();
            entity.Property(x => x.Instructions).HasMaxLength(4000);
            entity.Property(x => x.CommonMistakes).HasMaxLength(4000);
            entity.Property(x => x.IsModifiable).HasDefaultValue(false).IsRequired();
            entity.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.PrimaryMuscleGroup });
            // Una sola copia de cada ficha del catalogo por gimnasio. Los creados a mano tienen la clave
            // nula, y Postgres no considera iguales dos nulos, asi que no chocan entre si.
            entity.Property(x => x.CatalogKey).HasMaxLength(80);
            entity.Property(x => x.CatalogHash).HasMaxLength(64);
            entity.HasIndex(x => new { x.TenantId, x.CatalogKey }).IsUnique();
            entity.HasOne(x => x.Gym)
                .WithMany()
                .HasForeignKey(x => x.TenantId)
                .OnDelete(DeleteBehavior.Restrict);
            // El alternativo es otro ejercicio del mismo gimnasio. Restrict porque el borrado es
            // logico: nada deberia poder dejar una rutina apuntando a un ejercicio que ya no existe.
            entity.HasOne(x => x.AlternativeExercise)
                .WithMany()
                .HasForeignKey(x => x.AlternativeExerciseId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => _tenantProvider == null || x.TenantId == _tenantProvider.CurrentTenantId);
        });

        modelBuilder.Entity<ExerciseMedia>(entity =>
        {
            entity.ToTable("ExerciseMedia");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20).IsRequired();
            entity.Property(x => x.ContentType).HasMaxLength(80).IsRequired();
            entity.Property(x => x.FileName).HasMaxLength(260);
            entity.Property(x => x.ContentHash).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Bytes).IsRequired();
            // Un archivo de cada tipo por ejercicio: subir una segunda imagen reemplaza la anterior.
            // Lo impone la base y no solo el controlador, porque dos imagenes obligarian a cada
            // pantalla a elegir una y ninguna sabria cual.
            entity.HasIndex(x => new { x.ExerciseId, x.Kind }).IsUnique();
            entity.HasOne(x => x.Exercise)
                .WithMany(x => x.Media)
                .HasForeignKey(x => x.ExerciseId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasQueryFilter(x => _tenantProvider == null || x.TenantId == _tenantProvider.CurrentTenantId);
        });

        modelBuilder.Entity<ExerciseMachine>(entity =>
        {
            entity.ToTable("ExerciseMachines");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.ExerciseId, x.MachineId }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.MachineId });
            entity.HasOne(x => x.Exercise)
                .WithMany(x => x.Machines)
                .HasForeignKey(x => x.ExerciseId)
                .OnDelete(DeleteBehavior.Cascade);
            // Restrict, no Cascade: el borrado de una maquina es logico (Equipment.IsActive), y si
            // alguna vez se borrara de verdad es mejor que falle a que se lleve por delante en
            // silencio la asociacion de media biblioteca.
            entity.HasOne(x => x.Machine)
                .WithMany()
                .HasForeignKey(x => x.MachineId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => _tenantProvider == null || x.TenantId == _tenantProvider.CurrentTenantId);
        });

        // ---- Rutinas ----------------------------------------------------------------------------
        modelBuilder.Entity<Routine>(entity =>
        {
            entity.ToTable("Routines");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(RoutineRules.NameMaxLength).IsRequired();
            // Texto, igual que los enums del ejercicio: la columna se lee sola y el vocabulario es el
            // mismo que la pantalla muestra.
            entity.Property(x => x.Scope).HasConversion<string>().HasMaxLength(20).IsRequired();
            // date[] nativo de Postgres, igual que las etiquetas del ejercicio: es una lista corta y
            // cerrada de fechas, no un documento, y Npgsql la mapea sin conversor. Va aqui y no en una
            // tabla aparte porque no tiene nada propio que guardar — solo la fecha — y una tabla la
            // obligaria a un Include en cada lectura de rutina.
            entity.Property(x => x.Days).HasColumnType("date[]").IsRequired();
            entity.Property(x => x.Notes).HasMaxLength(RoutineRules.NotesMaxLength);
            entity.Property(x => x.CreatedBy).HasMaxLength(160);
            // El indice que responde "?que rutina tiene este socio hoy?", que es la consulta de la
            // pantalla del socio y la del entrenador.
            entity.HasIndex(x => new { x.TenantId, x.MemberId, x.EndDate });
            entity.HasIndex(x => new { x.TenantId, x.TrainerId });
            entity.HasOne(x => x.Member)
                .WithMany()
                .HasForeignKey(x => x.MemberId)
                .OnDelete(DeleteBehavior.Cascade);
            // Sin navegacion al User por lo mismo que en Member.TrainerId.
            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.TrainerId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => _tenantProvider == null || x.TenantId == _tenantProvider.CurrentTenantId);
        });

        modelBuilder.Entity<RoutineExercise>(entity =>
        {
            entity.ToTable("RoutineExercises");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Reps).HasMaxLength(RoutineRules.RepsMaxLength).IsRequired();
            entity.Property(x => x.Notes).HasMaxLength(RoutineRules.NotesMaxLength);
            entity.Property(x => x.TargetWeightKg).HasPrecision(6, 2);
            entity.HasIndex(x => new { x.RoutineId, x.Position });
            entity.HasOne(x => x.Routine)
                .WithMany(x => x.Exercises)
                .HasForeignKey(x => x.RoutineId)
                .OnDelete(DeleteBehavior.Cascade);
            // Restrict, no Cascade: el ejercicio se borra de forma logica (Exercise.IsActive) porque
            // 9.2 exige que las rutinas que ya lo usan lo sigan mostrando. Si alguna vez se borrara
            // de verdad, es mejor que falle a que vacie rutinas ya entregadas.
            entity.HasOne(x => x.Exercise)
                .WithMany()
                .HasForeignKey(x => x.ExerciseId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => _tenantProvider == null || x.TenantId == _tenantProvider.CurrentTenantId);
        });

        modelBuilder.Entity<WorkoutSet>(entity =>
        {
            entity.ToTable("WorkoutSets");
            entity.HasKey(x => x.Id);
            // decimal explicito, como el dinero: por defecto Npgsql mapearia a numeric sin precision y
            // 82.5 kg entraria bien pero la columna aceptaria cualquier cosa.
            entity.Property(x => x.WeightKg).HasPrecision(6, 2);

            // Lo que hace que marcar sea idempotente. La pantalla manda "voy por la serie 3", no "suma
            // una", asi que dos toques seguidos (o un reintento de la red, o el mismo socio con la app
            // abierta en dos sitios) tienen que dar el mismo resultado y no seis series. El indice lo
            // garantiza en la base y no solo en el codigo del controlador.
            entity.HasIndex(x => new { x.TenantId, x.MemberId, x.RoutineExerciseId, x.Date, x.SetNumber })
                .IsUnique();

            // El indice de la adherencia: "?que hizo este socio entre estas dos fechas?", que es la
            // consulta de la pantalla del entrenador y la del historial del socio.
            entity.HasIndex(x => new { x.TenantId, x.MemberId, x.Date });

            // Cascade: si alguna vez se borra de verdad la prescripcion, las series que colgaban de ella
            // no significan nada sueltas — no habria contra que compararlas. Hoy no llega a pasar, las
            // rutinas se borran de forma logica (Routine.IsActive), asi que lo cumplido sobrevive a que
            // el entrenador retire la rutina, que es justo lo que se quiere.
            entity.HasOne(x => x.RoutineExercise)
                .WithMany()
                .HasForeignKey(x => x.RoutineExerciseId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(x => x.Member)
                .WithMany()
                .HasForeignKey(x => x.MemberId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasQueryFilter(x => _tenantProvider == null || x.TenantId == _tenantProvider.CurrentTenantId);
        });

        // ---- Planes de alimentacion -------------------------------------------------------------
        modelBuilder.Entity<MealPlan>(entity =>
        {
            entity.ToTable("MealPlans");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(MealPlanRules.NameMaxLength).IsRequired();
            // Mismo date[] nativo que Routines.Days: es el mismo calendario.
            entity.Property(x => x.Days).HasColumnType("date[]").IsRequired();
            entity.Property(x => x.Breakfast).HasMaxLength(MealPlanRules.MealMaxLength);
            entity.Property(x => x.Lunch).HasMaxLength(MealPlanRules.MealMaxLength);
            entity.Property(x => x.Dinner).HasMaxLength(MealPlanRules.MealMaxLength);
            entity.Property(x => x.Notes).HasMaxLength(MealPlanRules.NotesMaxLength);
            entity.Property(x => x.CreatedBy).HasMaxLength(160);
            // El indice que responde "?que come este socio hoy?", que es la consulta de su pantalla.
            entity.HasIndex(x => new { x.TenantId, x.MemberId, x.EndDate });
            entity.HasIndex(x => new { x.TenantId, x.TrainerId });
            entity.HasOne(x => x.Member)
                .WithMany()
                .HasForeignKey(x => x.MemberId)
                .OnDelete(DeleteBehavior.Cascade);
            // Sin navegacion al User, por lo mismo que en Routine.TrainerId.
            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.TrainerId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => _tenantProvider == null || x.TenantId == _tenantProvider.CurrentTenantId);
        });

        modelBuilder.Entity<MemberAssessment>(entity =>
        {
            entity.ToTable("MemberAssessments");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Source).HasMaxLength(20).IsRequired();
            entity.Property(x => x.RecordedBy).HasMaxLength(160);
            entity.Property(x => x.Occupation).HasMaxLength(AssessmentRules.ShortTextMaxLength);
            entity.Property(x => x.ActivityLevel).HasMaxLength(20);
            entity.Property(x => x.SleepHours).HasPrecision(4, 1);
            entity.Property(x => x.PreferredSchedule).HasMaxLength(20);
            entity.Property(x => x.OtherActivities).HasMaxLength(AssessmentRules.TextMaxLength);
            entity.Property(x => x.TrainingExperience).HasMaxLength(20);
            entity.Property(x => x.Injuries).HasMaxLength(AssessmentRules.TextMaxLength);
            entity.Property(x => x.InjuredZones).HasColumnType("text[]").IsRequired();
            entity.Property(x => x.MedicalConditions).HasMaxLength(AssessmentRules.TextMaxLength);
            entity.Property(x => x.Medications).HasMaxLength(AssessmentRules.TextMaxLength);
            entity.Property(x => x.Goal).HasMaxLength(20);
            entity.Property(x => x.GoalNotes).HasMaxLength(AssessmentRules.TextMaxLength);
            entity.Property(x => x.Allergies).HasMaxLength(AssessmentRules.TextMaxLength);
            entity.Property(x => x.DietaryRestrictions).HasMaxLength(AssessmentRules.TextMaxLength);
            entity.Property(x => x.WaterLiters).HasPrecision(4, 1);
            entity.Property(x => x.Supplements).HasMaxLength(AssessmentRules.TextMaxLength);
            entity.Property(x => x.EatingNotes).HasMaxLength(AssessmentRules.TextMaxLength);
            entity.HasIndex(x => new { x.TenantId, x.MemberId, x.CreatedAt });
            entity.HasOne(x => x.Member)
                .WithMany()
                .HasForeignKey(x => x.MemberId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasQueryFilter(x => _tenantProvider == null || x.TenantId == _tenantProvider.CurrentTenantId);
        });

        modelBuilder.Entity<MealLog>(entity =>
        {
            entity.ToTable("MealLogs");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Meal).HasMaxLength(20).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(20).IsRequired();
            entity.Property(x => x.Note).HasMaxLength(AssessmentRules.TextMaxLength);
            // Una fila por socio, dia y comida: marcar dos veces corrige, no duplica.
            entity.HasIndex(x => new { x.TenantId, x.MemberId, x.Date, x.Meal }).IsUnique();
            entity.HasOne(x => x.Member)
                .WithMany()
                .HasForeignKey(x => x.MemberId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasQueryFilter(x => _tenantProvider == null || x.TenantId == _tenantProvider.CurrentTenantId);
        });

        modelBuilder.Entity<UserToken>(entity =>
        {
            entity.ToTable("UserTokens");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TokenHash).HasMaxLength(128).IsRequired();
            entity.HasIndex(x => x.TokenHash);
            entity.HasIndex(x => new { x.UserId, x.Purpose });
            entity.HasOne(x => x.User)
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            // Intentionally no HasQueryFilter (same reasoning as User): resolved before tenant context exists.
        });

        modelBuilder.Entity<SaasSubscription>(entity =>
        {
            entity.ToTable("SaasSubscriptions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.PlanType).HasMaxLength(60).IsRequired();
            entity.HasIndex(x => new { x.TenantId, x.EndDate });
            // Tenant-filtered: a gym can only ever read its own SaaS subscription.
            entity.HasQueryFilter(x => _tenantProvider == null || x.TenantId == _tenantProvider.CurrentTenantId);
        });

        modelBuilder.Entity<SaasInvoice>(entity =>
        {
            entity.ToTable("SaasInvoices");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            entity.Property(x => x.InvoiceUrl).HasMaxLength(500);
            entity.HasIndex(x => new { x.TenantId, x.IssuedAt });
            entity.HasQueryFilter(x => _tenantProvider == null || x.TenantId == _tenantProvider.CurrentTenantId);
        });
    }
}
