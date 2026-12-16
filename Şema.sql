begin;

-- Image Type
create table image_type (
    id         integer primary key,
    created_at timestamp with time zone,
    name       text,
    updated_at timestamp with time zone,
    cached_at  timestamp with time zone not null
);

-- GameStatus
create table game_status (
    id         integer primary key,
    created_at timestamp with time zone,
    status     text not null,
    updated_at timestamp with time zone,
    cached_at  timestamp with time zone not null
);

-- GameType
create table game_type (
    id         integer primary key,
    created_at timestamp with time zone,
    type       text not null,
    updated_at timestamp with time zone,
    cached_at  timestamp with time zone not null
);

-- Genre
create table genre (
    id         integer primary key,
    created_at timestamp with time zone,
    name       text not null,
    slug       text,
    updated_at timestamp with time zone,
    url        text,
    cached_at  timestamp with time zone not null,
    constraint genre_slug_key unique (slug)
);

-- Company
create table company (
    id          integer primary key,
    country     integer,
    created_at  timestamp with time zone,
    description text,
    name        text not null,
    slug        text,
    start_date  timestamp with time zone,
    updated_at  timestamp with time zone,
    url         text,
    cached_at   timestamp with time zone not null,
    constraint company_slug_key unique (slug)
);

-- Platform
create table platform (
    id               integer primary key,
    abbreviation     text,
    alternative_name text,
    created_at       timestamp with time zone,
    generation       integer,
    name             text not null,
    slug             text,
    summary          text,
    updated_at       timestamp with time zone,
    url              text,
    cached_at        timestamp with time zone not null,
    constraint platform_slug_key unique (slug)
);

-- Release Date Region
create table release_date_region (
    id         integer primary key,
    region     text not null,
    created_at timestamp with time zone,
    updated_at timestamp with time zone,
    cached_at  timestamp with time zone not null
);

-- Release Date Status
create table release_date_status (
    id          integer primary key,
    name        text not null,
    description text,
    created_at  timestamp with time zone,
    updated_at  timestamp with time zone,
    cached_at   timestamp with time zone not null
);

-- Game
create table game (
    id                 integer primary key,
    name               text not null,
    created_at         timestamp with time zone,
    first_release_date timestamp with time zone,
    slug               text,
    storyline          text,
    summary            text,
    updated_at         timestamp with time zone,
    url                text,
    cached_at          timestamp with time zone not null,
    game_status        integer,
    game_type          integer,
    constraint game_slug_key       unique (slug),
    constraint game_game_status_fk foreign key (game_status)
        references game_status (id) on delete restrict,
    constraint game_game_type_fk   foreign key (game_type)
        references game_type (id) on delete restrict
);

create index game_game_status_idx on game (game_status);
create index game_game_type_idx   on game (game_type);

-- Alternative Names
create table alternative_name (
    id        integer primary key,
    game      integer,
    name      text not null,
    comment   text,
    cached_at timestamp with time zone not null,
    constraint alternative_name_game_fk foreign key (game)
        references game (id) on delete cascade
);

create index alternative_name_game_idx on alternative_name (game);

-- Artworks
create table artwork (
    id         integer primary key,
    game       integer,
    height     integer,
    width      integer,
    image_id   text,
    image_type integer,
    url        text,
    cached_at  timestamp with time zone not null,
    constraint artwork_game_fk foreign key (game)
        references game (id) on delete cascade,
    constraint artwork_image_type_fk foreign key (image_type)
        references image_type (id) on delete restrict
);

create index artwork_game_idx       on artwork (game);
create index artwork_image_type_idx on artwork (image_type);

-- Cover
create table cover (
    id         integer primary key,
    game       integer,
    height     integer,
    width      integer,
    image_id   text,
    image_type integer,
    url        text,
    cached_at  timestamp with time zone not null,
    constraint cover_game_fk foreign key (game)
        references game (id) on delete cascade,
    constraint cover_image_type_fk foreign key (image_type)
        references image_type (id) on delete restrict
);

create index cover_game_idx       on cover (game);
create index cover_image_type_idx on cover (image_type);

-- Screenshot
create table screenshot (
    id        integer primary key,
    game      integer,
    height    integer,
    width     integer,
    image_id  text,
    url       text,
    cached_at timestamp with time zone not null,
    constraint screenshot_game_fk foreign key (game)
        references game (id) on delete cascade
);

create index screenshot_game_idx on screenshot (game);

-- Game - Genre
create table game_genre (
    game      integer not null,
    genre     integer not null,
    cached_at timestamp with time zone not null,
    constraint game_genre_pkey primary key (game, genre),
    constraint game_genre_game_fk  foreign key (game)
        references game (id) on delete cascade,
    constraint game_genre_genre_fk foreign key (genre)
        references genre (id) on delete restrict
);

create index game_genre_genre_idx on game_genre (genre);

-- Game - Platform
create table game_platform (
    game      integer not null,
    platform  integer not null,
    cached_at timestamp with time zone not null,
    constraint game_platform_pkey primary key (game, platform),
    constraint game_platform_game_fk    foreign key (game)
        references game (id) on delete cascade,
    constraint game_platform_platform_fk foreign key (platform)
        references platform (id) on delete restrict
);

create index game_platform_platform_idx on game_platform (platform);

-- Involved Company
create table involved_company (
    id         integer primary key,
    company    integer,
    game       integer,
    developer  boolean,
    porting    boolean,
    publisher  boolean,
    supporting boolean,
    created_at timestamp with time zone,
    updated_at timestamp with time zone,
    cached_at  timestamp with time zone not null,
    constraint involved_company_game_fk    foreign key (game)
        references game (id) on delete cascade,
    constraint involved_company_company_fk foreign key (company)
        references company (id) on delete restrict
);

create index involved_company_game_idx    on involved_company (game);
create index involved_company_company_idx on involved_company (company);

-- Release Date
create table release_date (
    id                  integer primary key,
    created_at          timestamp with time zone,
    date                timestamp with time zone not null,
    game                integer,
    platform            integer,
    release_region      integer,
    status              integer,
    updated_at          timestamp with time zone,
    cached_at           timestamp with time zone not null,
    constraint release_date_game_fk foreign key (game)
        references game (id) on delete cascade,
    constraint release_date_platform_fk foreign key (platform)
        references platform (id) on delete restrict,
    constraint release_date_release_region_fk foreign key (release_region)
        references release_date_region (id) on delete restrict,
    constraint release_date_status_fk foreign key (status)
        references release_date_status (id) on delete restrict
);

create index release_date_game_idx            on release_date (game);
create index release_date_platform_idx        on release_date (platform);
create index release_date_release_region_idx  on release_date (release_region);
create index release_date_status_idx          on release_date (status);

-- User Icon
create table user_icon (
    id         integer generated always as identity primary key,
    url        varchar(500) not null,
    created_at timestamp with time zone not null default now(),
    updated_at timestamp with time zone
);

-- User Account
create table user_account (
    id         integer generated always as identity primary key,
    username   varchar(32) not null,
    password   varchar(255) not null,
    icon       integer,
    created_at timestamp with time zone not null default now(),
    updated_at timestamp with time zone,
    constraint user_account_user_icon_fk foreign key (icon)
        references user_icon (id) on delete set null
);

create unique index user_account_username_lower_key on user_account (lower(username));
create index user_account_icon_idx on user_account (icon);

-- Review
create table review (
    id          integer generated always as identity primary key,
    game        integer not null,
    posted_by   integer not null,
    rating      integer not null,
    review_text text not null,
    created_at  timestamp with time zone not null default now(),
    updated_at  timestamp with time zone,
    constraint review_rating_check check (rating between 1 and 10),
    constraint review_game_fk foreign key (game)
        references game (id) on delete cascade,
    constraint review_user_account_fk foreign key (posted_by)
        references user_account (id) on delete cascade
);

create index review_game_idx      on review (game);
create index review_posted_by_idx on review (posted_by);

commit;
