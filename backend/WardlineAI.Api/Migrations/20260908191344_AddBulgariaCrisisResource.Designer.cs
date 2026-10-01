using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using WardlineAI.Api.Data;

#nullable disable

namespace WardlineAI.Api.Migrations
{
    [DbContext(typeof(WardlineDbContext))]
    [Migration("20260908191344_AddBulgariaCrisisResource")]
    partial class AddBulgariaCrisisResource
    {
        protected override void BuildTargetModel(ModelBuilder modelBuilder)
        {
#pragma warning disable 612, 618
            modelBuilder
                .HasAnnotation("ProductVersion", "10.0.11")
                .HasAnnotation("Relational:MaxIdentifierLength", 63);

            NpgsqlModelBuilderExtensions.UseIdentityByDefaultColumns(modelBuilder);

            modelBuilder.Entity("WardlineAI.Api.Entities.ActionPlan.ActionPlan", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id")
                        .HasDefaultValueSql("gen_random_uuid()");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("created_at")
                        .HasDefaultValueSql("now()");

                    b.Property<DateTimeOffset?>("LastAdaptedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("last_adapted_at");

                    b.Property<Guid>("RiskAssessmentId")
                        .HasColumnType("uuid")
                        .HasColumnName("risk_assessment_id");

                    b.Property<string>("Status")
                        .IsRequired()
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)")
                        .HasColumnName("status");

                    b.Property<string>("Structure")
                        .HasColumnType("jsonb")
                        .HasColumnName("structure");

                    b.Property<string>("Title")
                        .IsRequired()
                        .HasMaxLength(255)
                        .HasColumnType("character varying(255)")
                        .HasColumnName("title");

                    b.Property<DateTimeOffset>("UpdatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("updated_at")
                        .HasDefaultValueSql("now()");

                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid")
                        .HasColumnName("user_id");

                    b.HasKey("Id")
                        .HasName("pk_action_plans");

                    b.HasIndex("RiskAssessmentId")
                        .HasDatabaseName("ix_action_plans_risk_assessment_id");

                    b.HasIndex("Status", "LastAdaptedAt")
                        .HasDatabaseName("ix_action_plans_status_last_adapted_at");

                    b.HasIndex("UserId", "Status")
                        .HasDatabaseName("ix_action_plans_user_id_status");

                    b.ToTable("action_plans", (string)null);
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.ActionPlan.ActionPlanTask", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id")
                        .HasDefaultValueSql("gen_random_uuid()");

                    b.Property<Guid>("ActionPlanId")
                        .HasColumnType("uuid")
                        .HasColumnName("action_plan_id");

                    b.Property<DateTimeOffset?>("CompletedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("completed_at");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("created_at")
                        .HasDefaultValueSql("now()");

                    b.Property<string>("Description")
                        .HasColumnType("text")
                        .HasColumnName("description");

                    b.Property<DateOnly?>("DueDate")
                        .HasColumnType("date")
                        .HasColumnName("due_date");

                    b.Property<bool>("IsCompleted")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("boolean")
                        .HasDefaultValue(false)
                        .HasColumnName("is_completed");

                    b.Property<string>("Tag")
                        .HasMaxLength(32)
                        .HasColumnType("character varying(32)")
                        .HasColumnName("tag");

                    b.Property<string>("TemplateId")
                        .HasMaxLength(100)
                        .HasColumnType("character varying(100)")
                        .HasColumnName("template_id");

                    b.Property<string>("Title")
                        .IsRequired()
                        .HasMaxLength(255)
                        .HasColumnType("character varying(255)")
                        .HasColumnName("title");

                    b.Property<DateTimeOffset>("UpdatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("updated_at")
                        .HasDefaultValueSql("now()");

                    b.HasKey("Id")
                        .HasName("pk_action_plan_tasks");

                    b.HasIndex("ActionPlanId", "DueDate")
                        .HasDatabaseName("ix_action_plan_tasks_action_plan_id_due_date");

                    b.ToTable("action_plan_tasks", (string)null);
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.Chat.Conversation", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id")
                        .HasDefaultValueSql("gen_random_uuid()");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("created_at")
                        .HasDefaultValueSql("now()");

                    b.Property<string>("CurrentNodeId")
                        .HasMaxLength(100)
                        .HasColumnType("character varying(100)")
                        .HasColumnName("current_node_id");

                    b.Property<DateTimeOffset?>("EndedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("ended_at");

                    b.Property<DateTimeOffset>("StartedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("started_at")
                        .HasDefaultValueSql("now()");

                    b.Property<string>("Title")
                        .HasMaxLength(255)
                        .HasColumnType("character varying(255)")
                        .HasColumnName("title");

                    b.Property<DateTimeOffset>("UpdatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("updated_at")
                        .HasDefaultValueSql("now()");

                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid")
                        .HasColumnName("user_id");

                    b.HasKey("Id")
                        .HasName("pk_conversations");

                    b.HasIndex("UserId")
                        .HasDatabaseName("ix_conversations_user_id");

                    b.ToTable("conversations", (string)null);
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.Chat.Message", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id")
                        .HasDefaultValueSql("gen_random_uuid()");

                    b.Property<string>("Content")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("content");

                    b.Property<Guid>("ConversationId")
                        .HasColumnType("uuid")
                        .HasColumnName("conversation_id");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("created_at")
                        .HasDefaultValueSql("now()");

                    b.Property<string>("EmotionTag")
                        .HasMaxLength(30)
                        .HasColumnType("character varying(30)")
                        .HasColumnName("emotion_tag");

                    b.Property<string>("Role")
                        .IsRequired()
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)")
                        .HasColumnName("role");

                    b.HasKey("Id")
                        .HasName("pk_messages");

                    b.HasIndex("ConversationId")
                        .HasDatabaseName("ix_messages_conversation_id");

                    b.ToTable("messages", (string)null);
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.Diary.DiaryInsights", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id")
                        .HasDefaultValueSql("gen_random_uuid()");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("created_at")
                        .HasDefaultValueSql("now()");

                    b.Property<int>("EntryCount")
                        .HasColumnType("integer")
                        .HasColumnName("entry_count");

                    b.Property<DateTimeOffset>("GeneratedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("generated_at")
                        .HasDefaultValueSql("now()");

                    b.Property<string>("Insights")
                        .IsRequired()
                        .ValueGeneratedOnAdd()
                        .HasColumnType("jsonb")
                        .HasColumnName("insights")
                        .HasDefaultValueSql("'{\"insights\":[]}'::jsonb");

                    b.Property<int>("MinimumEntries")
                        .HasColumnType("integer")
                        .HasColumnName("minimum_entries");

                    b.Property<string>("Status")
                        .IsRequired()
                        .HasMaxLength(32)
                        .HasColumnType("character varying(32)")
                        .HasColumnName("status");

                    b.Property<DateTimeOffset>("UpdatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("updated_at")
                        .HasDefaultValueSql("now()");

                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid")
                        .HasColumnName("user_id");

                    b.HasKey("Id")
                        .HasName("pk_diary_insights");

                    b.HasIndex("GeneratedAt")
                        .HasDatabaseName("ix_diary_insights_generated_at");

                    b.HasIndex("UserId")
                        .IsUnique()
                        .HasDatabaseName("ix_diary_insights_user_id");

                    b.ToTable("diary_insights", null, t =>
                        {
                            t.HasCheckConstraint("ck_diary_insights_status", "status IN ('ok', 'not_enough_data')");
                        });
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.Diary.JournalEntry", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id")
                        .HasDefaultValueSql("gen_random_uuid()");

                    b.Property<string>("ClientEntryId")
                        .HasMaxLength(64)
                        .HasColumnType("character varying(64)")
                        .HasColumnName("client_entry_id");

                    b.Property<int>("Craving")
                        .HasColumnType("integer")
                        .HasColumnName("craving");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("created_at")
                        .HasDefaultValueSql("now()");

                    b.Property<DateOnly>("EntryDate")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("date")
                        .HasColumnName("entry_date")
                        .HasDefaultValueSql("CURRENT_DATE");

                    b.Property<int>("Mood")
                        .HasColumnType("integer")
                        .HasColumnName("mood");

                    b.Property<string>("Note")
                        .HasColumnType("text")
                        .HasColumnName("note");

                    b.Property<string>("Triggers")
                        .IsRequired()
                        .ValueGeneratedOnAdd()
                        .HasColumnType("jsonb")
                        .HasColumnName("triggers")
                        .HasDefaultValueSql("'{\"tags\":[]}'::jsonb");

                    b.Property<DateTimeOffset>("UpdatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("updated_at")
                        .HasDefaultValueSql("now()");

                    b.Property<bool>("UsedToday")
                        .HasColumnType("boolean")
                        .HasColumnName("used_today");

                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid")
                        .HasColumnName("user_id");

                    b.Property<string>("WhatHelped")
                        .IsRequired()
                        .ValueGeneratedOnAdd()
                        .HasColumnType("jsonb")
                        .HasColumnName("what_helped")
                        .HasDefaultValueSql("'{\"tags\":[]}'::jsonb");

                    b.HasKey("Id")
                        .HasName("pk_journal_entries");

                    b.HasIndex("UserId", "ClientEntryId")
                        .IsUnique()
                        .HasDatabaseName("ix_journal_entries_user_id_client_entry_id")
                        .HasFilter("client_entry_id IS NOT NULL");

                    b.HasIndex("UserId", "EntryDate")
                        .HasDatabaseName("ix_journal_entries_user_id_entry_date");

                    b.ToTable("journal_entries", (string)null);
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.Education.EducationalContent", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id")
                        .HasDefaultValueSql("gen_random_uuid()");

                    b.Property<string>("Body")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("body");

                    b.Property<string>("Category")
                        .HasMaxLength(100)
                        .HasColumnType("character varying(100)")
                        .HasColumnName("category");

                    b.Property<string>("ContentType")
                        .IsRequired()
                        .HasMaxLength(32)
                        .HasColumnType("character varying(32)")
                        .HasColumnName("content_type");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("created_at")
                        .HasDefaultValueSql("now()");

                    b.Property<bool>("IsPublished")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("boolean")
                        .HasDefaultValue(true)
                        .HasColumnName("is_published");

                    b.Property<string>("Slug")
                        .HasMaxLength(255)
                        .HasColumnType("character varying(255)")
                        .HasColumnName("slug");

                    b.Property<string>("TargetModes")
                        .IsRequired()
                        .ValueGeneratedOnAdd()
                        .HasColumnType("jsonb")
                        .HasColumnName("target_modes")
                        .HasDefaultValueSql("'[]'::jsonb");

                    b.Property<string>("Title")
                        .IsRequired()
                        .HasMaxLength(255)
                        .HasColumnType("character varying(255)")
                        .HasColumnName("title");

                    b.Property<DateTimeOffset>("UpdatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("updated_at")
                        .HasDefaultValueSql("now()");

                    b.HasKey("Id")
                        .HasName("pk_educational_content");

                    b.HasIndex("Slug")
                        .IsUnique()
                        .HasDatabaseName("ix_educational_content_slug");

                    b.ToTable("educational_content", null, t =>
                        {
                            t.HasCheckConstraint("ck_educational_content_content_type", "content_type IN ('video', 'story', 'simulation', 'quiz', 'testimonial')");
                        });

                    b.HasData(
                        new
                        {
                            Id = new Guid("6b7c8d9e-3f4a-4b5c-9d8e-2f3a4b5c6d01"),
                            Body = "{\"url\":\"https://example.org/videos/triggers.mp4\",\"durationSeconds\":180}",
                            Category = "Основи",
                            ContentType = "video",
                            CreatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                            IsPublished = true,
                            Slug = "kakvo-e-triger",
                            TargetModes = "[\"problem\"]",
                            Title = "Какво е тригер?",
                            UpdatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0))
                        },
                        new
                        {
                            Id = new Guid("6b7c8d9e-3f4a-4b5c-9d8e-2f3a4b5c6d02"),
                            Body = "{\"paragraphs\":[\"Денят започна спокойно.\",\"После нещо го провокира.\",\"Той спря и потърси помощ, вместо да продължи по стария начин.\"]}",
                            Category = "Възстановяване",
                            ContentType = "story",
                            CreatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                            IsPublished = true,
                            Slug = "edin-truden-den",
                            TargetModes = "[\"problem\"]",
                            Title = "Един труден ден",
                            UpdatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0))
                        },
                        new
                        {
                            Id = new Guid("6b7c8d9e-3f4a-4b5c-9d8e-2f3a4b5c6d03"),
                            Body = "{\"steps\":[{\"prompt\":\"Забелязваш признаци на криза. Какво правиш първо?\",\"choices\":[\"Питаш спокойно как е\",\"Веднага звъниш на всички\"]},{\"prompt\":\"Той не иска да говори. Какво следва?\",\"choices\":[\"Оставяш пространство и оставаш наблизо\",\"Настояваш веднага\"]}]}",
                            Category = "Практика",
                            ContentType = "simulation",
                            CreatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                            IsPublished = true,
                            Slug = "kak-da-reagirash-v-kriza",
                            TargetModes = "[\"problem\",\"parent\"]",
                            Title = "Как да реагираш в криза",
                            UpdatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0))
                        },
                        new
                        {
                            Id = new Guid("6b7c8d9e-3f4a-4b5c-9d8e-2f3a4b5c6d04"),
                            Body = "{\"questions\":[{\"prompt\":\"Кое е първата стъпка при криза?\",\"options\":[\"Изслушване\",\"Игнориране\"],\"correctIndex\":0}]}",
                            Category = "Основи",
                            ContentType = "quiz",
                            CreatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                            IsPublished = true,
                            Slug = "proveri-znaniyata-si",
                            TargetModes = "[]",
                            Title = "Провери знанията си",
                            UpdatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0))
                        },
                        new
                        {
                            Id = new Guid("6b7c8d9e-3f4a-4b5c-9d8e-2f3a4b5c6d05"),
                            Body = "{\"quote\":\"Пътят не беше лесен, но не бях сам(а) в него.\",\"author\":\"Анонимен родител\"}",
                            Category = "Истории",
                            ContentType = "testimonial",
                            CreatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                            IsPublished = true,
                            Slug = "ne-sym-sam-v-tova",
                            TargetModes = "[\"parent\",\"friend\"]",
                            Title = "Не съм сам(а) в това",
                            UpdatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0))
                        });
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.Gamification.Badge", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id")
                        .HasDefaultValueSql("gen_random_uuid()");

                    b.Property<string>("Code")
                        .IsRequired()
                        .HasMaxLength(100)
                        .HasColumnType("character varying(100)")
                        .HasColumnName("code");

                    b.Property<string>("Conditions")
                        .HasColumnType("jsonb")
                        .HasColumnName("conditions");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("created_at")
                        .HasDefaultValueSql("now()");

                    b.Property<string>("Description")
                        .HasColumnType("text")
                        .HasColumnName("description");

                    b.Property<string>("IconUrl")
                        .HasMaxLength(500)
                        .HasColumnType("character varying(500)")
                        .HasColumnName("icon_url");

                    b.Property<string>("Name")
                        .IsRequired()
                        .HasMaxLength(255)
                        .HasColumnType("character varying(255)")
                        .HasColumnName("name");

                    b.Property<DateTimeOffset>("UpdatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("updated_at")
                        .HasDefaultValueSql("now()");

                    b.HasKey("Id")
                        .HasName("pk_badges");

                    b.HasIndex("Code")
                        .IsUnique()
                        .HasDatabaseName("ix_badges_code");

                    b.ToTable("badges", (string)null);

                    b.HasData(
                        new
                        {
                            Id = new Guid("8c4d5e6f-1a2b-4c3d-8e9f-0a1b2c3d4e01"),
                            Code = "first_journal_entry",
                            Conditions = "{\"journal_entries_count\":1}",
                            CreatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                            Description = "Написа първия си запис в дневника.",
                            Name = "Първи стъпки",
                            UpdatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0))
                        },
                        new
                        {
                            Id = new Guid("8c4d5e6f-1a2b-4c3d-8e9f-0a1b2c3d4e02"),
                            Code = "seven_day_streak",
                            Conditions = "{\"streak_days\":7}",
                            CreatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                            Description = "Води дневник седем дни подред.",
                            Name = "Седмица на размисъл",
                            UpdatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0))
                        },
                        new
                        {
                            Id = new Guid("8c4d5e6f-1a2b-4c3d-8e9f-0a1b2c3d4e03"),
                            Code = "first_action_plan_completed",
                            Conditions = "{\"action_plans_completed\":1}",
                            CreatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                            Description = "Завърши първия си план за действие.",
                            Name = "План в действие",
                            UpdatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0))
                        },
                        new
                        {
                            Id = new Guid("8c4d5e6f-1a2b-4c3d-8e9f-0a1b2c3d4e04"),
                            Code = "reached_out",
                            Conditions = "{\"sos_events_count\":1}",
                            CreatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                            Description = "Използва SOS функцията, за да потърсиш помощ, когато имаше нужда.",
                            Name = "Потърси помощ",
                            UpdatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0))
                        },
                        new
                        {
                            Id = new Guid("8c4d5e6f-1a2b-4c3d-8e9f-0a1b2c3d4e05"),
                            Code = "trusted_circle",
                            Conditions = "{\"trusted_contacts_count\":1}",
                            CreatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                            Description = "Добави доверен контакт.",
                            Name = "Кръг на доверието",
                            UpdatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0))
                        });
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.Gamification.ChallengeTemplate", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id")
                        .HasDefaultValueSql("gen_random_uuid()");

                    b.Property<string>("Code")
                        .IsRequired()
                        .HasMaxLength(100)
                        .HasColumnType("character varying(100)")
                        .HasColumnName("code");

                    b.Property<string>("CompletionEvent")
                        .IsRequired()
                        .HasMaxLength(32)
                        .HasColumnType("character varying(32)")
                        .HasColumnName("completion_event");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("created_at")
                        .HasDefaultValueSql("now()");

                    b.Property<string>("Description")
                        .HasColumnType("text")
                        .HasColumnName("description");

                    b.Property<bool>("IsActive")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("boolean")
                        .HasDefaultValue(true)
                        .HasColumnName("is_active");

                    b.Property<int>("RequiredCount")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("integer")
                        .HasDefaultValue(1)
                        .HasColumnName("required_count");

                    b.Property<string>("Title")
                        .IsRequired()
                        .HasMaxLength(255)
                        .HasColumnType("character varying(255)")
                        .HasColumnName("title");

                    b.Property<DateTimeOffset>("UpdatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("updated_at")
                        .HasDefaultValueSql("now()");

                    b.HasKey("Id")
                        .HasName("pk_challenge_templates");

                    b.HasIndex("Code")
                        .IsUnique()
                        .HasDatabaseName("ix_challenge_templates_code");

                    b.ToTable("challenge_templates", null, t =>
                        {
                            t.HasCheckConstraint("ck_challenge_templates_completion_event", "completion_event IN ('diary_entry_logged', 'action_plan_task_completed')");
                        });

                    b.HasData(
                        new
                        {
                            Id = new Guid("5a6b7c8d-2e3f-4a5b-9c8d-1e2f3a4b5c01"),
                            Code = "log_mood_today",
                            CompletionEvent = "diary_entry_logged",
                            CreatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                            Description = "Направи един запис в дневника днес.",
                            IsActive = true,
                            RequiredCount = 1,
                            Title = "Отбележи настроението си днес",
                            UpdatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0))
                        },
                        new
                        {
                            Id = new Guid("5a6b7c8d-2e3f-4a5b-9c8d-1e2f3a4b5c02"),
                            Code = "complete_one_task_today",
                            CompletionEvent = "action_plan_task_completed",
                            CreatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                            Description = "Отметни поне една задача от плана си днес.",
                            IsActive = true,
                            RequiredCount = 1,
                            Title = "Направи една малка стъпка",
                            UpdatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0))
                        },
                        new
                        {
                            Id = new Guid("5a6b7c8d-2e3f-4a5b-9c8d-1e2f3a4b5c03"),
                            Code = "complete_two_tasks_today",
                            CompletionEvent = "action_plan_task_completed",
                            CreatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                            Description = "Отметни две задачи от плана си днес.",
                            IsActive = true,
                            RequiredCount = 2,
                            Title = "Завърши 2 стъпки от плана",
                            UpdatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0))
                        },
                        new
                        {
                            Id = new Guid("5a6b7c8d-2e3f-4a5b-9c8d-1e2f3a4b5c04"),
                            Code = "reflect_in_diary",
                            CompletionEvent = "diary_entry_logged",
                            CreatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                            Description = "Запиши какво ти помогна днес в дневника.",
                            IsActive = true,
                            RequiredCount = 1,
                            Title = "Отдели момент за размисъл",
                            UpdatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0))
                        },
                        new
                        {
                            Id = new Guid("5a6b7c8d-2e3f-4a5b-9c8d-1e2f3a4b5c05"),
                            Code = "check_in_twice",
                            CompletionEvent = "diary_entry_logged",
                            CreatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                            Description = "Направи два записа в дневника днес.",
                            IsActive = true,
                            RequiredCount = 2,
                            Title = "Провери се сутрин и вечер",
                            UpdatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0))
                        });
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.Gamification.DailyChallengeAssignment", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id")
                        .HasDefaultValueSql("gen_random_uuid()");

                    b.Property<DateOnly>("AssignedDate")
                        .HasColumnType("date")
                        .HasColumnName("assigned_date");

                    b.Property<Guid>("ChallengeTemplateId")
                        .HasColumnType("uuid")
                        .HasColumnName("challenge_template_id");

                    b.Property<DateTimeOffset?>("CompletedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("completed_at");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("created_at")
                        .HasDefaultValueSql("now()");

                    b.Property<bool>("IsCompleted")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("boolean")
                        .HasDefaultValue(false)
                        .HasColumnName("is_completed");

                    b.Property<int>("Progress")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("integer")
                        .HasDefaultValue(0)
                        .HasColumnName("progress");

                    b.Property<DateTimeOffset>("UpdatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("updated_at")
                        .HasDefaultValueSql("now()");

                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid")
                        .HasColumnName("user_id");

                    b.HasKey("Id")
                        .HasName("pk_daily_challenge_assignments");

                    b.HasIndex("ChallengeTemplateId")
                        .HasDatabaseName("ix_daily_challenge_assignments_challenge_template_id");

                    b.HasIndex("UserId", "AssignedDate")
                        .HasDatabaseName("ix_daily_challenge_assignments_user_id_assigned_date");

                    b.HasIndex("UserId", "AssignedDate", "ChallengeTemplateId")
                        .IsUnique()
                        .HasDatabaseName("ix_daily_challenge_assignments_user_id_assigned_date_challenge");

                    b.ToTable("daily_challenge_assignments", (string)null);
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.Gamification.UserBadge", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id")
                        .HasDefaultValueSql("gen_random_uuid()");

                    b.Property<DateTimeOffset>("AwardedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("awarded_at")
                        .HasDefaultValueSql("now()");

                    b.Property<Guid>("BadgeId")
                        .HasColumnType("uuid")
                        .HasColumnName("badge_id");

                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid")
                        .HasColumnName("user_id");

                    b.HasKey("Id")
                        .HasName("pk_user_badges");

                    b.HasIndex("BadgeId")
                        .HasDatabaseName("ix_user_badges_badge_id");

                    b.HasIndex("UserId", "BadgeId")
                        .IsUnique()
                        .HasDatabaseName("ix_user_badges_user_id_badge_id");

                    b.ToTable("user_badges", (string)null);
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.Gamification.UserPoints", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id")
                        .HasDefaultValueSql("gen_random_uuid()");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("created_at")
                        .HasDefaultValueSql("now()");

                    b.Property<int>("Level")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("integer")
                        .HasDefaultValue(1)
                        .HasColumnName("level");

                    b.Property<int>("TotalPoints")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("integer")
                        .HasDefaultValue(0)
                        .HasColumnName("total_points");

                    b.Property<DateTimeOffset>("UpdatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("updated_at")
                        .HasDefaultValueSql("now()");

                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid")
                        .HasColumnName("user_id");

                    b.HasKey("Id")
                        .HasName("pk_user_points");

                    b.HasIndex("UserId")
                        .IsUnique()
                        .HasDatabaseName("ix_user_points_user_id");

                    b.ToTable("user_points", (string)null);
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.Progress.ProgressSnapshot", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id")
                        .HasDefaultValueSql("gen_random_uuid()");

                    b.Property<int?>("ActivityMinutes")
                        .HasColumnType("integer")
                        .HasColumnName("activity_minutes");

                    b.Property<int?>("Craving")
                        .HasColumnType("integer")
                        .HasColumnName("craving");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("created_at")
                        .HasDefaultValueSql("now()");

                    b.Property<int?>("Mood")
                        .HasColumnType("integer")
                        .HasColumnName("mood");

                    b.Property<double?>("SleepHours")
                        .HasColumnType("double precision")
                        .HasColumnName("sleep_hours");

                    b.Property<DateOnly>("SnapshotDate")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("date")
                        .HasColumnName("snapshot_date")
                        .HasDefaultValueSql("CURRENT_DATE");

                    b.Property<int?>("TasksCompleted")
                        .HasColumnType("integer")
                        .HasColumnName("tasks_completed");

                    b.Property<int?>("TasksTotal")
                        .HasColumnType("integer")
                        .HasColumnName("tasks_total");

                    b.Property<DateTimeOffset>("UpdatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("updated_at")
                        .HasDefaultValueSql("now()");

                    b.Property<bool?>("UsedToday")
                        .HasColumnType("boolean")
                        .HasColumnName("used_today");

                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid")
                        .HasColumnName("user_id");

                    b.HasKey("Id")
                        .HasName("pk_progress_snapshots");

                    b.HasIndex("UserId", "SnapshotDate")
                        .IsUnique()
                        .HasDatabaseName("ix_progress_snapshots_user_id_snapshot_date");

                    b.ToTable("progress_snapshots", (string)null);
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.RiskAssessment.RiskAssessment", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id")
                        .HasDefaultValueSql("gen_random_uuid()");

                    b.Property<string>("Answers")
                        .HasColumnType("jsonb")
                        .HasColumnName("answers");

                    b.Property<DateTimeOffset>("AssessedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("assessed_at")
                        .HasDefaultValueSql("now()");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("created_at")
                        .HasDefaultValueSql("now()");

                    b.Property<string>("Notes")
                        .HasColumnType("text")
                        .HasColumnName("notes");

                    b.Property<string>("RiskLevel")
                        .IsRequired()
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)")
                        .HasColumnName("risk_level");

                    b.Property<int?>("Score")
                        .HasColumnType("integer")
                        .HasColumnName("score");

                    b.Property<DateTimeOffset>("UpdatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("updated_at")
                        .HasDefaultValueSql("now()");

                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid")
                        .HasColumnName("user_id");

                    b.HasKey("Id")
                        .HasName("pk_risk_assessments");

                    b.HasIndex("UserId")
                        .HasDatabaseName("ix_risk_assessments_user_id");

                    b.ToTable("risk_assessments", (string)null);
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.RiskAssessment.RiskAssessmentQuestion", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id")
                        .HasDefaultValueSql("gen_random_uuid()");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("created_at")
                        .HasDefaultValueSql("now()");

                    b.Property<string>("Dimension")
                        .IsRequired()
                        .HasMaxLength(32)
                        .HasColumnType("character varying(32)")
                        .HasColumnName("dimension");

                    b.Property<int>("DisplayOrder")
                        .HasColumnType("integer")
                        .HasColumnName("display_order");

                    b.Property<bool>("IsActive")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("boolean")
                        .HasDefaultValue(true)
                        .HasColumnName("is_active");

                    b.Property<string>("Kind")
                        .IsRequired()
                        .HasMaxLength(16)
                        .HasColumnType("character varying(16)")
                        .HasColumnName("kind");

                    b.Property<string>("Options")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("options");

                    b.Property<string>("Prompt")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("prompt");

                    b.Property<DateTimeOffset>("UpdatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("updated_at")
                        .HasDefaultValueSql("now()");

                    b.HasKey("Id")
                        .HasName("pk_risk_assessment_questions");

                    b.HasIndex("IsActive", "DisplayOrder")
                        .HasDatabaseName("ix_risk_assessment_questions_is_active_display_order");

                    b.ToTable("risk_assessment_questions", null, t =>
                        {
                            t.HasCheckConstraint("ck_risk_assessment_questions_dimension", "dimension IN ('substance_use_frequency', 'mental_state', 'family_environment', 'school_problems', 'social_contacts', 'depressive_symptoms')");

                            t.HasCheckConstraint("ck_risk_assessment_questions_kind", "kind IN ('scale', 'choice')");
                        });

                    b.HasData(
                        new
                        {
                            Id = new Guid("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0001"),
                            CreatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                            Dimension = "substance_use_frequency",
                            DisplayOrder = 10,
                            IsActive = true,
                            Kind = "scale",
                            Options = "[{\"value\":0,\"label\":\"\\u041D\\u0438\\u043A\\u043E\\u0433\\u0430\"},{\"value\":1,\"label\":\"\\u0412\\u0435\\u0434\\u043D\\u044A\\u0436 \\u0438\\u043B\\u0438 \\u0434\\u0432\\u0430 \\u043F\\u044A\\u0442\\u0438\"},{\"value\":2,\"label\":\"\\u041D\\u044F\\u043A\\u043E\\u043B\\u043A\\u043E \\u043F\\u044A\\u0442\\u0438 \\u043C\\u0435\\u0441\\u0435\\u0447\\u043D\\u043E\"},{\"value\":3,\"label\":\"\\u0421\\u0435\\u0434\\u043C\\u0438\\u0447\\u043D\\u043E \\u0438\\u043B\\u0438 \\u043F\\u043E-\\u0447\\u0435\\u0441\\u0442\\u043E\"}]",
                            Prompt = "Колко често си употребявал(а) алкохол или други вещества през последния месец?",
                            UpdatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0))
                        },
                        new
                        {
                            Id = new Guid("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0002"),
                            CreatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                            Dimension = "substance_use_frequency",
                            DisplayOrder = 20,
                            IsActive = true,
                            Kind = "scale",
                            Options = "[{\"value\":0,\"label\":\"\\u041D\\u0438\\u043A\\u043E\\u0433\\u0430\"},{\"value\":1,\"label\":\"\\u0420\\u044F\\u0434\\u043A\\u043E\"},{\"value\":2,\"label\":\"\\u041F\\u043E\\u043D\\u044F\\u043A\\u043E\\u0433\\u0430\"},{\"value\":3,\"label\":\"\\u0427\\u0435\\u0441\\u0442\\u043E\"}]",
                            Prompt = "Случвало ли се е да употребиш повече, отколкото си възнамерявал(а)?",
                            UpdatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0))
                        },
                        new
                        {
                            Id = new Guid("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0003"),
                            CreatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                            Dimension = "mental_state",
                            DisplayOrder = 30,
                            IsActive = true,
                            Kind = "scale",
                            Options = "[{\"value\":0,\"label\":\"\\u0421\\u043F\\u043E\\u043A\\u043E\\u0439\\u043D\\u043E\"},{\"value\":1,\"label\":\"\\u041F\\u043E-\\u0441\\u043A\\u043E\\u0440\\u043E \\u0434\\u043E\\u0431\\u0440\\u043E\"},{\"value\":2,\"label\":\"\\u041F\\u0440\\u043E\\u043C\\u0435\\u043D\\u043B\\u0438\\u0432\\u043E\"},{\"value\":3,\"label\":\"\\u0422\\u0435\\u0436\\u043A\\u043E\"}]",
                            Prompt = "Как би описал(а) настроението си през последните две седмици?",
                            UpdatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0))
                        },
                        new
                        {
                            Id = new Guid("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0004"),
                            CreatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                            Dimension = "mental_state",
                            DisplayOrder = 40,
                            IsActive = true,
                            Kind = "scale",
                            Options = "[{\"value\":0,\"label\":\"\\u041D\\u0438\\u043A\\u043E\\u0433\\u0430\"},{\"value\":1,\"label\":\"\\u0420\\u044F\\u0434\\u043A\\u043E\"},{\"value\":2,\"label\":\"\\u041F\\u043E\\u043D\\u044F\\u043A\\u043E\\u0433\\u0430\"},{\"value\":3,\"label\":\"\\u041F\\u043E\\u0447\\u0442\\u0438 \\u0432\\u0441\\u0435\\u043A\\u0438 \\u0434\\u0435\\u043D\"}]",
                            Prompt = "Колко често се чувстваш тревожен(а) или напрегнат(а)?",
                            UpdatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0))
                        },
                        new
                        {
                            Id = new Guid("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0005"),
                            CreatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                            Dimension = "family_environment",
                            DisplayOrder = 50,
                            IsActive = true,
                            Kind = "scale",
                            Options = "[{\"value\":0,\"label\":\"\\u041D\\u0438\\u043A\\u043E\\u0433\\u0430\"},{\"value\":1,\"label\":\"\\u0420\\u044F\\u0434\\u043A\\u043E\"},{\"value\":2,\"label\":\"\\u041F\\u043E\\u043D\\u044F\\u043A\\u043E\\u0433\\u0430\"},{\"value\":3,\"label\":\"\\u0427\\u0435\\u0441\\u0442\\u043E\"}]",
                            Prompt = "Колко често има напрежение или конфликти вкъщи?",
                            UpdatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0))
                        },
                        new
                        {
                            Id = new Guid("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0006"),
                            CreatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                            Dimension = "family_environment",
                            DisplayOrder = 60,
                            IsActive = true,
                            Kind = "scale",
                            Options = "[{\"value\":0,\"label\":\"\\u0414\\u0430, \\u0432\\u0438\\u043D\\u0430\\u0433\\u0438\"},{\"value\":1,\"label\":\"\\u0414\\u0430, \\u043E\\u0431\\u0438\\u043A\\u043D\\u043E\\u0432\\u0435\\u043D\\u043E\"},{\"value\":2,\"label\":\"\\u0420\\u044F\\u0434\\u043A\\u043E\"},{\"value\":3,\"label\":\"\\u041D\\u0435\"}]",
                            Prompt = "Имаш ли възрастен вкъщи, на когото можеш да разчиташ?",
                            UpdatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0))
                        },
                        new
                        {
                            Id = new Guid("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0007"),
                            CreatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                            Dimension = "school_problems",
                            DisplayOrder = 70,
                            IsActive = true,
                            Kind = "scale",
                            Options = "[{\"value\":0,\"label\":\"\\u041D\\u0438\\u043A\\u043E\\u0433\\u0430\"},{\"value\":1,\"label\":\"\\u0420\\u044F\\u0434\\u043A\\u043E\"},{\"value\":2,\"label\":\"\\u041F\\u043E\\u043D\\u044F\\u043A\\u043E\\u0433\\u0430\"},{\"value\":3,\"label\":\"\\u0427\\u0435\\u0441\\u0442\\u043E\"}]",
                            Prompt = "Колко често отсъстваш от училище без основателна причина?",
                            UpdatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0))
                        },
                        new
                        {
                            Id = new Guid("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0008"),
                            CreatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                            Dimension = "school_problems",
                            DisplayOrder = 80,
                            IsActive = true,
                            Kind = "choice",
                            Options = "[{\"value\":0,\"label\":\"\\u0421\\u043F\\u0440\\u0430\\u0432\\u044F\\u043C \\u0441\\u0435 \\u0434\\u043E\\u0431\\u0440\\u0435\"},{\"value\":1,\"label\":\"\\u0418\\u043C\\u0430\\u043C \\u043F\\u0440\\u043E\\u0431\\u043B\\u0435\\u043C\\u0438 \\u0441 \\u043E\\u0446\\u0435\\u043D\\u043A\\u0438\\u0442\\u0435\"},{\"value\":2,\"label\":\"\\u0418\\u043C\\u0430\\u043C \\u043F\\u0440\\u043E\\u0431\\u043B\\u0435\\u043C\\u0438 \\u0441 \\u043F\\u043E\\u0432\\u0435\\u0434\\u0435\\u043D\\u0438\\u0435\\u0442\\u043E\"},{\"value\":3,\"label\":\"\\u041D\\u0435 \\u0445\\u043E\\u0434\\u044F \\u0440\\u0435\\u0434\\u043E\\u0432\\u043D\\u043E\"}]",
                            Prompt = "Кое описва най-добре положението ти в училище сега?",
                            UpdatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0))
                        },
                        new
                        {
                            Id = new Guid("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0009"),
                            CreatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                            Dimension = "social_contacts",
                            DisplayOrder = 90,
                            IsActive = true,
                            Kind = "choice",
                            Options = "[{\"value\":0,\"label\":\"\\u0421 \\u043F\\u0440\\u0438\\u044F\\u0442\\u0435\\u043B\\u0438, \\u043A\\u043E\\u0438\\u0442\\u043E \\u043D\\u0435 \\u0443\\u043F\\u043E\\u0442\\u0440\\u0435\\u0431\\u044F\\u0432\\u0430\\u0442 \\u0430\\u043B\\u043A\\u043E\\u0445\\u043E\\u043B/\\u043D\\u0430\\u0440\\u043A\\u043E\\u0442\\u0438\\u0446\\u0438\"},{\"value\":1,\"label\":\"\\u0412 \\u0441\\u043C\\u0435\\u0441\\u0435\\u043D\\u0430 \\u043A\\u043E\\u043C\\u043F\\u0430\\u043D\\u0438\\u044F\"},{\"value\":2,\"label\":\"\\u0421\\u0430\\u043C(\\u0430)\"},{\"value\":3,\"label\":\"\\u0421 \\u043F\\u0440\\u0438\\u044F\\u0442\\u0435\\u043B\\u0438, \\u043A\\u043E\\u0438\\u0442\\u043E \\u0443\\u043F\\u043E\\u0442\\u0440\\u0435\\u0431\\u044F\\u0432\\u0430\\u0442 \\u0430\\u043B\\u043A\\u043E\\u0445\\u043E\\u043B/\\u043D\\u0430\\u0440\\u043A\\u043E\\u0442\\u0438\\u0446\\u0438\"}]",
                            Prompt = "С кого прекарваш най-много от свободното си време?",
                            UpdatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0))
                        },
                        new
                        {
                            Id = new Guid("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0010"),
                            CreatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                            Dimension = "social_contacts",
                            DisplayOrder = 100,
                            IsActive = true,
                            Kind = "scale",
                            Options = "[{\"value\":0,\"label\":\"\\u041D\\u0438\\u043A\\u043E\\u0433\\u0430\"},{\"value\":1,\"label\":\"\\u0420\\u044F\\u0434\\u043A\\u043E\"},{\"value\":2,\"label\":\"\\u041F\\u043E\\u043D\\u044F\\u043A\\u043E\\u0433\\u0430\"},{\"value\":3,\"label\":\"\\u041F\\u043E\\u0447\\u0442\\u0438 \\u0432\\u0438\\u043D\\u0430\\u0433\\u0438\"}]",
                            Prompt = "Колко често се чувстваш самотен(а)?",
                            UpdatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0))
                        },
                        new
                        {
                            Id = new Guid("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0011"),
                            CreatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                            Dimension = "depressive_symptoms",
                            DisplayOrder = 110,
                            IsActive = true,
                            Kind = "scale",
                            Options = "[{\"value\":0,\"label\":\"\\u041D\\u0438\\u043A\\u043E\\u0433\\u0430\"},{\"value\":1,\"label\":\"\\u0420\\u044F\\u0434\\u043A\\u043E\"},{\"value\":2,\"label\":\"\\u041F\\u043E\\u043D\\u044F\\u043A\\u043E\\u0433\\u0430\"},{\"value\":3,\"label\":\"\\u041F\\u043E\\u0447\\u0442\\u0438 \\u0432\\u0441\\u0435\\u043A\\u0438 \\u0434\\u0435\\u043D\"}]",
                            Prompt = "Колко често губиш интерес към неща, които са ти носили радост?",
                            UpdatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0))
                        },
                        new
                        {
                            Id = new Guid("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0012"),
                            CreatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                            Dimension = "depressive_symptoms",
                            DisplayOrder = 120,
                            IsActive = true,
                            Kind = "scale",
                            Options = "[{\"value\":0,\"label\":\"\\u0421\\u043F\\u043E\\u043A\\u043E\\u0439\\u043D\\u043E\"},{\"value\":1,\"label\":\"\\u0421 \\u043B\\u0435\\u043A\\u0438 \\u0437\\u0430\\u0442\\u0440\\u0443\\u0434\\u043D\\u0435\\u043D\\u0438\\u044F\"},{\"value\":2,\"label\":\"\\u041B\\u043E\\u0448\\u043E\"},{\"value\":3,\"label\":\"\\u041F\\u043E\\u0447\\u0442\\u0438 \\u043D\\u0435 \\u0441\\u043F\\u044F\"}]",
                            Prompt = "Как спиш през последните две седмици?",
                            UpdatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0))
                        });
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.RiskPrediction.RiskPredictions", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id")
                        .HasDefaultValueSql("gen_random_uuid()");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("created_at")
                        .HasDefaultValueSql("now()");

                    b.Property<int>("EntryCount")
                        .HasColumnType("integer")
                        .HasColumnName("entry_count");

                    b.Property<DateTimeOffset>("GeneratedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("generated_at")
                        .HasDefaultValueSql("now()");

                    b.Property<int>("MinimumEntries")
                        .HasColumnType("integer")
                        .HasColumnName("minimum_entries");

                    b.Property<string>("Predictions")
                        .IsRequired()
                        .ValueGeneratedOnAdd()
                        .HasColumnType("jsonb")
                        .HasColumnName("predictions")
                        .HasDefaultValueSql("'{\"predictions\":[]}'::jsonb");

                    b.Property<string>("Status")
                        .IsRequired()
                        .HasMaxLength(32)
                        .HasColumnType("character varying(32)")
                        .HasColumnName("status");

                    b.Property<DateTimeOffset>("UpdatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("updated_at")
                        .HasDefaultValueSql("now()");

                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid")
                        .HasColumnName("user_id");

                    b.HasKey("Id")
                        .HasName("pk_risk_predictions");

                    b.HasIndex("GeneratedAt")
                        .HasDatabaseName("ix_risk_predictions_generated_at");

                    b.HasIndex("UserId")
                        .IsUnique()
                        .HasDatabaseName("ix_risk_predictions_user_id");

                    b.ToTable("risk_predictions", null, t =>
                        {
                            t.HasCheckConstraint("ck_risk_predictions_status", "status IN ('ok', 'not_enough_data')");
                        });
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.Safety.CrisisResource", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id")
                        .HasDefaultValueSql("gen_random_uuid()");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("created_at")
                        .HasDefaultValueSql("now()");

                    b.Property<string>("Description")
                        .HasColumnType("text")
                        .HasColumnName("description");

                    b.Property<bool>("IsActive")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("boolean")
                        .HasDefaultValue(true)
                        .HasColumnName("is_active");

                    b.Property<string>("Name")
                        .IsRequired()
                        .HasMaxLength(255)
                        .HasColumnType("character varying(255)")
                        .HasColumnName("name");

                    b.Property<string>("PhoneNumber")
                        .HasMaxLength(50)
                        .HasColumnType("character varying(50)")
                        .HasColumnName("phone_number");

                    b.Property<string>("Region")
                        .HasMaxLength(100)
                        .HasColumnType("character varying(100)")
                        .HasColumnName("region");

                    b.Property<DateTimeOffset>("UpdatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("updated_at")
                        .HasDefaultValueSql("now()");

                    b.Property<string>("Url")
                        .HasMaxLength(500)
                        .HasColumnType("character varying(500)")
                        .HasColumnName("url");

                    b.HasKey("Id")
                        .HasName("pk_crisis_resources");

                    b.HasIndex("Name")
                        .IsUnique()
                        .HasDatabaseName("ix_crisis_resources_name");

                    b.ToTable("crisis_resources", (string)null);

                    b.HasData(
                        new
                        {
                            Id = new Guid("2f1a6b1e-0d1f-4c9a-9a3e-1b1f0c5d7a01"),
                            CreatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                            Description = "Free, confidential 24/7 crisis support across the United States.",
                            IsActive = true,
                            Name = "988 Suicide & Crisis Lifeline",
                            PhoneNumber = "988",
                            Region = "US",
                            UpdatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                            Url = "https://988lifeline.org"
                        },
                        new
                        {
                            Id = new Guid("2f1a6b1e-0d1f-4c9a-9a3e-1b1f0c5d7a02"),
                            CreatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                            Description = "24/7 text-based crisis support.",
                            IsActive = true,
                            Name = "Crisis Text Line",
                            PhoneNumber = "741741",
                            Region = "US",
                            UpdatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                            Url = "https://www.crisistextline.org"
                        },
                        new
                        {
                            Id = new Guid("2f1a6b1e-0d1f-4c9a-9a3e-1b1f0c5d7a03"),
                            CreatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                            Description = "24/7 confidential emotional support in the UK and Ireland.",
                            IsActive = true,
                            Name = "Samaritans",
                            PhoneNumber = "116123",
                            Region = "UK",
                            UpdatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                            Url = "https://www.samaritans.org"
                        },
                        new
                        {
                            Id = new Guid("2f1a6b1e-0d1f-4c9a-9a3e-1b1f0c5d7a04"),
                            CreatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                            Description = "Directory of crisis centres worldwide.",
                            IsActive = true,
                            Name = "International Association for Suicide Prevention",
                            Region = "GLOBAL",
                            UpdatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                            Url = "https://www.iasp.info/resources/Crisis_Centres/"
                        },
                        new
                        {
                            Id = new Guid("2f1a6b1e-0d1f-4c9a-9a3e-1b1f0c5d7a05"),
                            CreatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                            Description = "Безплатен, денонощен номер за спешна помощ в България и навсякъде в ЕС.",
                            IsActive = true,
                            Name = "112 — Единен европейски номер за спешни повиквания",
                            PhoneNumber = "112",
                            Region = "BG",
                            UpdatedAt = new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0))
                        });
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.Safety.SafeModeContact", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id")
                        .HasDefaultValueSql("gen_random_uuid()");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("created_at")
                        .HasDefaultValueSql("now()");

                    b.Property<Guid>("SafeModeStatusId")
                        .HasColumnType("uuid")
                        .HasColumnName("safe_mode_status_id");

                    b.Property<Guid>("TrustedContactId")
                        .HasColumnType("uuid")
                        .HasColumnName("trusted_contact_id");

                    b.HasKey("Id")
                        .HasName("pk_safe_mode_contacts");

                    b.HasIndex("TrustedContactId")
                        .HasDatabaseName("ix_safe_mode_contacts_trusted_contact_id");

                    b.HasIndex("SafeModeStatusId", "TrustedContactId")
                        .IsUnique()
                        .HasDatabaseName("ix_safe_mode_contacts_safe_mode_status_id_trusted_contact_id");

                    b.ToTable("safe_mode_contacts", (string)null);
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.Safety.SafeModeLocation", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id")
                        .HasDefaultValueSql("gen_random_uuid()");

                    b.Property<double>("Latitude")
                        .HasColumnType("double precision")
                        .HasColumnName("latitude");

                    b.Property<double>("Longitude")
                        .HasColumnType("double precision")
                        .HasColumnName("longitude");

                    b.Property<DateTimeOffset>("RecordedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("recorded_at")
                        .HasDefaultValueSql("now()");

                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid")
                        .HasColumnName("user_id");

                    b.HasKey("Id")
                        .HasName("pk_safe_mode_locations");

                    b.HasIndex("UserId")
                        .IsUnique()
                        .HasDatabaseName("ix_safe_mode_locations_user_id");

                    b.ToTable("safe_mode_locations", (string)null);
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.Safety.SafeModeStatus", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id")
                        .HasDefaultValueSql("gen_random_uuid()");

                    b.Property<DateTimeOffset?>("ActivatedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("activated_at");

                    b.Property<int>("InactivityThresholdMinutes")
                        .HasColumnType("integer")
                        .HasColumnName("inactivity_threshold_minutes");

                    b.Property<bool>("IsActive")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("boolean")
                        .HasDefaultValue(false)
                        .HasColumnName("is_active");

                    b.Property<DateTimeOffset?>("LastActivityAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("last_activity_at");

                    b.Property<DateTimeOffset?>("LastAlertSentAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("last_alert_sent_at");

                    b.Property<DateTimeOffset>("UpdatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("updated_at")
                        .HasDefaultValueSql("now()");

                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid")
                        .HasColumnName("user_id");

                    b.HasKey("Id")
                        .HasName("pk_safe_mode_statuses");

                    b.HasIndex("UserId")
                        .IsUnique()
                        .HasDatabaseName("ix_safe_mode_statuses_user_id");

                    b.HasIndex("IsActive", "LastActivityAt")
                        .HasDatabaseName("ix_safe_mode_statuses_is_active_last_activity_at");

                    b.ToTable("safe_mode_statuses", (string)null);
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.Safety.SosEvent", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id")
                        .HasDefaultValueSql("gen_random_uuid()");

                    b.Property<string>("Details")
                        .HasColumnType("text")
                        .HasColumnName("details");

                    b.Property<int>("NotificationAttempts")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("integer")
                        .HasDefaultValue(0)
                        .HasColumnName("notification_attempts");

                    b.Property<string>("NotificationStatus")
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)")
                        .HasColumnName("notification_status");

                    b.Property<DateTimeOffset?>("ResolvedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("resolved_at");

                    b.Property<string>("Status")
                        .IsRequired()
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)")
                        .HasColumnName("status");

                    b.Property<DateTimeOffset>("TriggeredAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("triggered_at")
                        .HasDefaultValueSql("now()");

                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid")
                        .HasColumnName("user_id");

                    b.HasKey("Id")
                        .HasName("pk_sos_events");

                    b.HasIndex("UserId")
                        .HasDatabaseName("ix_sos_events_user_id");

                    b.ToTable("sos_events", (string)null);
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.Safety.TrustedContact", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id")
                        .HasDefaultValueSql("gen_random_uuid()");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("created_at")
                        .HasDefaultValueSql("now()");

                    b.Property<byte[]>("EncryptedEmail")
                        .HasColumnType("bytea")
                        .HasColumnName("encrypted_email");

                    b.Property<byte[]>("EncryptedName")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("encrypted_name");

                    b.Property<byte[]>("EncryptedPhoneNumber")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("encrypted_phone_number");

                    b.Property<int>("Priority")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("integer")
                        .HasDefaultValue(0)
                        .HasColumnName("priority");

                    b.Property<string>("Relationship")
                        .HasMaxLength(100)
                        .HasColumnType("character varying(100)")
                        .HasColumnName("relationship");

                    b.Property<DateTimeOffset>("UpdatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("updated_at")
                        .HasDefaultValueSql("now()");

                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid")
                        .HasColumnName("user_id");

                    b.HasKey("Id")
                        .HasName("pk_trusted_contacts");

                    b.HasIndex("UserId")
                        .HasDatabaseName("ix_trusted_contacts_user_id");

                    b.ToTable("trusted_contacts", (string)null);
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.User", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id")
                        .HasDefaultValueSql("gen_random_uuid()");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("created_at")
                        .HasDefaultValueSql("now()");

                    b.Property<DateTimeOffset?>("DeletedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("deleted_at");

                    b.Property<bool>("IsActive")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("boolean")
                        .HasDefaultValue(true)
                        .HasColumnName("is_active");

                    b.Property<string>("Mode")
                        .HasMaxLength(16)
                        .HasColumnType("character varying(16)")
                        .HasColumnName("mode");

                    b.Property<string>("Preferences")
                        .IsRequired()
                        .ValueGeneratedOnAdd()
                        .HasColumnType("jsonb")
                        .HasColumnName("preferences")
                        .HasDefaultValueSql("'{\"notificationsEnabled\":true,\"safeModeDefault\":false,\"appLockEnabled\":false,\"language\":\"bg\"}'::jsonb");

                    b.Property<DateTimeOffset>("UpdatedAt")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("updated_at")
                        .HasDefaultValueSql("now()");

                    b.HasKey("Id")
                        .HasName("pk_users");

                    b.HasIndex("DeletedAt")
                        .HasDatabaseName("ix_users_deleted_at");

                    b.ToTable("users", null, t =>
                        {
                            t.HasCheckConstraint("ck_users_mode", "mode IS NULL OR mode IN ('problem', 'parent', 'friend')");
                        });
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.ActionPlan.ActionPlan", b =>
                {
                    b.HasOne("WardlineAI.Api.Entities.RiskAssessment.RiskAssessment", "RiskAssessment")
                        .WithMany("ActionPlans")
                        .HasForeignKey("RiskAssessmentId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_action_plans_risk_assessments_risk_assessment_id");

                    b.HasOne("WardlineAI.Api.Entities.User", "User")
                        .WithMany("ActionPlans")
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired()
                        .HasConstraintName("fk_action_plans_users_user_id");

                    b.Navigation("RiskAssessment");

                    b.Navigation("User");
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.ActionPlan.ActionPlanTask", b =>
                {
                    b.HasOne("WardlineAI.Api.Entities.ActionPlan.ActionPlan", "ActionPlan")
                        .WithMany("Tasks")
                        .HasForeignKey("ActionPlanId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_action_plan_tasks_action_plans_action_plan_id");

                    b.Navigation("ActionPlan");
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.Chat.Conversation", b =>
                {
                    b.HasOne("WardlineAI.Api.Entities.User", "User")
                        .WithMany("Conversations")
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired()
                        .HasConstraintName("fk_conversations_users_user_id");

                    b.Navigation("User");
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.Chat.Message", b =>
                {
                    b.HasOne("WardlineAI.Api.Entities.Chat.Conversation", "Conversation")
                        .WithMany("Messages")
                        .HasForeignKey("ConversationId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_messages_conversations_conversation_id");

                    b.Navigation("Conversation");
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.Diary.DiaryInsights", b =>
                {
                    b.HasOne("WardlineAI.Api.Entities.User", "User")
                        .WithOne("DiaryInsights")
                        .HasForeignKey("WardlineAI.Api.Entities.Diary.DiaryInsights", "UserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired()
                        .HasConstraintName("fk_diary_insights_users_user_id");

                    b.Navigation("User");
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.Diary.JournalEntry", b =>
                {
                    b.HasOne("WardlineAI.Api.Entities.User", "User")
                        .WithMany("JournalEntries")
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired()
                        .HasConstraintName("fk_journal_entries_users_user_id");

                    b.Navigation("User");
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.Gamification.DailyChallengeAssignment", b =>
                {
                    b.HasOne("WardlineAI.Api.Entities.Gamification.ChallengeTemplate", "ChallengeTemplate")
                        .WithMany("Assignments")
                        .HasForeignKey("ChallengeTemplateId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired()
                        .HasConstraintName("fk_daily_challenge_assignments_challenge_templates_challenge_t");

                    b.HasOne("WardlineAI.Api.Entities.User", "User")
                        .WithMany()
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired()
                        .HasConstraintName("fk_daily_challenge_assignments_users_user_id");

                    b.Navigation("ChallengeTemplate");

                    b.Navigation("User");
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.Gamification.UserBadge", b =>
                {
                    b.HasOne("WardlineAI.Api.Entities.Gamification.Badge", "Badge")
                        .WithMany("UserBadges")
                        .HasForeignKey("BadgeId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_user_badges_badges_badge_id");

                    b.HasOne("WardlineAI.Api.Entities.User", "User")
                        .WithMany("UserBadges")
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired()
                        .HasConstraintName("fk_user_badges_users_user_id");

                    b.Navigation("Badge");

                    b.Navigation("User");
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.Gamification.UserPoints", b =>
                {
                    b.HasOne("WardlineAI.Api.Entities.User", "User")
                        .WithOne("UserPoints")
                        .HasForeignKey("WardlineAI.Api.Entities.Gamification.UserPoints", "UserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired()
                        .HasConstraintName("fk_user_points_users_user_id");

                    b.Navigation("User");
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.Progress.ProgressSnapshot", b =>
                {
                    b.HasOne("WardlineAI.Api.Entities.User", "User")
                        .WithMany("ProgressSnapshots")
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired()
                        .HasConstraintName("fk_progress_snapshots_users_user_id");

                    b.Navigation("User");
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.RiskAssessment.RiskAssessment", b =>
                {
                    b.HasOne("WardlineAI.Api.Entities.User", "User")
                        .WithMany("RiskAssessments")
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired()
                        .HasConstraintName("fk_risk_assessments_users_user_id");

                    b.Navigation("User");
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.RiskPrediction.RiskPredictions", b =>
                {
                    b.HasOne("WardlineAI.Api.Entities.User", "User")
                        .WithOne("RiskPredictions")
                        .HasForeignKey("WardlineAI.Api.Entities.RiskPrediction.RiskPredictions", "UserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired()
                        .HasConstraintName("fk_risk_predictions_users_user_id");

                    b.Navigation("User");
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.Safety.SafeModeContact", b =>
                {
                    b.HasOne("WardlineAI.Api.Entities.Safety.SafeModeStatus", "SafeModeStatus")
                        .WithMany("DesignatedContacts")
                        .HasForeignKey("SafeModeStatusId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_safe_mode_contacts_safe_mode_statuses_safe_mode_status_id");

                    b.HasOne("WardlineAI.Api.Entities.Safety.TrustedContact", "TrustedContact")
                        .WithMany()
                        .HasForeignKey("TrustedContactId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_safe_mode_contacts_trusted_contacts_trusted_contact_id");

                    b.Navigation("SafeModeStatus");

                    b.Navigation("TrustedContact");
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.Safety.SafeModeLocation", b =>
                {
                    b.HasOne("WardlineAI.Api.Entities.User", "User")
                        .WithOne("SafeModeLocation")
                        .HasForeignKey("WardlineAI.Api.Entities.Safety.SafeModeLocation", "UserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired()
                        .HasConstraintName("fk_safe_mode_locations_users_user_id");

                    b.Navigation("User");
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.Safety.SafeModeStatus", b =>
                {
                    b.HasOne("WardlineAI.Api.Entities.User", "User")
                        .WithOne("SafeModeStatus")
                        .HasForeignKey("WardlineAI.Api.Entities.Safety.SafeModeStatus", "UserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired()
                        .HasConstraintName("fk_safe_mode_statuses_users_user_id");

                    b.Navigation("User");
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.Safety.SosEvent", b =>
                {
                    b.HasOne("WardlineAI.Api.Entities.User", "User")
                        .WithMany("SosEvents")
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired()
                        .HasConstraintName("fk_sos_events_users_user_id");

                    b.Navigation("User");
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.Safety.TrustedContact", b =>
                {
                    b.HasOne("WardlineAI.Api.Entities.User", "User")
                        .WithMany("TrustedContacts")
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired()
                        .HasConstraintName("fk_trusted_contacts_users_user_id");

                    b.Navigation("User");
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.ActionPlan.ActionPlan", b =>
                {
                    b.Navigation("Tasks");
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.Chat.Conversation", b =>
                {
                    b.Navigation("Messages");
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.Gamification.Badge", b =>
                {
                    b.Navigation("UserBadges");
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.Gamification.ChallengeTemplate", b =>
                {
                    b.Navigation("Assignments");
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.RiskAssessment.RiskAssessment", b =>
                {
                    b.Navigation("ActionPlans");
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.Safety.SafeModeStatus", b =>
                {
                    b.Navigation("DesignatedContacts");
                });

            modelBuilder.Entity("WardlineAI.Api.Entities.User", b =>
                {
                    b.Navigation("ActionPlans");

                    b.Navigation("Conversations");

                    b.Navigation("DiaryInsights");

                    b.Navigation("JournalEntries");

                    b.Navigation("ProgressSnapshots");

                    b.Navigation("RiskAssessments");

                    b.Navigation("RiskPredictions");

                    b.Navigation("SafeModeLocation");

                    b.Navigation("SafeModeStatus");

                    b.Navigation("SosEvents");

                    b.Navigation("TrustedContacts");

                    b.Navigation("UserBadges");

                    b.Navigation("UserPoints");
                });
#pragma warning restore 612, 618
        }
    }
}
